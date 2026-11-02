using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Upstream;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Upstream;

/// <summary><see cref="AiSitesApi"/>: the innovayse-ai <c>/internal/sites</c> calls and the chat stream reader.</summary>
public sealed class AiSitesApiTests
{
    private const string Key = "sk-AI-SECRET";

    private const string GrantJson =
        "{\"externalRef\":\"hp1-inv-7\",\"packageCode\":\"isites.credits\",\"granted\":100,\"spent\":30,\"unspent\":70,\"refunded\":0,\"isRefunded\":false,\"expired\":0}";

    private static (AiSitesApi Api, FakeHttp Http) Create(TimeSpan? timeout = null)
    {
        var http = new FakeHttp();
        return (new AiSitesApi(http, new UpstreamEndpoint(new Uri("http://ai-api:8080"), Key, timeout ?? TimeSpan.FromSeconds(20))), http);
    }

    [Fact]
    public async Task Credit_calls_send_the_service_key_and_normalised_owners_on_the_documented_routes()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"ownerRef\":\"hp1:abc\",\"balance\":70,\"held\":0,\"available\":70,\"paused\":true}");
        http.On(HttpMethod.Get, "/internal/sites/credits/hp1:abc/grants/", HttpStatusCode.OK, GrantJson);
        http.On(HttpMethod.Post, "/internal/sites/credits/grant", HttpStatusCode.OK, GrantJson);
        http.On(HttpMethod.Post, "/internal/sites/credits/revoke", HttpStatusCode.OK, GrantJson);
        http.On(HttpMethod.Post, "/internal/sites/owners/", HttpStatusCode.NoContent);

        var credits = await api.GetCreditsAsync("HP1:abc", CancellationToken.None);
        await api.GrantAsync("HP1:abc", 100, "hp1-inv-7", "isites.credits", CancellationToken.None);
        await api.RevokeAsync("hp1:abc", "hp1-inv-7", 40, CancellationToken.None);
        var grant = await api.GetGrantAsync("hp1:abc", "hp1-inv-7", CancellationToken.None);
        await api.PauseAsync("hp1:abc", "hp1-inv-8", CancellationToken.None);
        await api.ResumeAsync("hp1:abc", "hp1-inv-9", CancellationToken.None);

        credits.Available.Should().Be(70);
        credits.Paused.Should().BeTrue();
        grant!.Unspent.Should().Be(70);
        http.Requests.Select(r => $"{r.Method} {r.PathAndQuery}").Should().Equal(
            "GET /internal/sites/credits/hp1:abc",
            "POST /internal/sites/credits/grant",
            "POST /internal/sites/credits/revoke",
            "GET /internal/sites/credits/hp1:abc/grants/hp1-inv-7",
            "POST /internal/sites/owners/pause",
            "POST /internal/sites/owners/resume");
        http.Requests.Should().OnlyContain(r => r.Headers["X-Service-Key"] == Key && !r.Headers.ContainsKey("X-Api-Key"));
        var granted = JsonDocument.Parse(http.Requests[1].Body).RootElement;
        granted.GetProperty("ownerRef").GetString().Should().Be("hp1:abc");
        granted.GetProperty("credits").GetDecimal().Should().Be(100);
        granted.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
        granted.GetProperty("packageCode").GetString().Should().Be("isites.credits");
        JsonDocument.Parse(http.Requests[2].Body).RootElement.GetProperty("refundedCredits").GetDecimal().Should().Be(40);
    }

    [Fact]
    public async Task An_unknown_grant_reads_as_null()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/internal/sites/credits/hp1:abc/grants/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        (await api.GetGrantAsync("hp1:abc", "hp1-inv-1", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task A_grant_conflict_is_an_UpstreamException_with_its_code()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/internal/sites/credits/grant", HttpStatusCode.Conflict, "{\"type\":\"CREDIT_GRANT_CONFLICT\",\"status\":409}");

        var thrown = (await ((Func<Task>)(() => api.GrantAsync("hp1:abc", 1, "x", "p", CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be("CREDIT_GRANT_CONFLICT");
    }

    [Fact]
    public async Task Chat_reads_frames_split_across_reads_ignores_comments_and_needs_no_timeout()
    {
        var (api, http) = Create(TimeSpan.FromMilliseconds(50));
        var payload = ": keep-alive\n\nevent: conversation.started\ndata: {\"conversationId\":\"c-1\"}\n\nevent: message.delta\ndata: {\"text\":\"Hel\"}\n\nevent: message.delta\ndata: {\"text\":\"lo\"}\n\nevent: done\ndata: {}\n\n";
        http.On(HttpMethod.Post, "/internal/sites/chat", async (_, _) =>
        {
            await Task.Delay(200);
            var content = new StreamContent(new TrickleStream(Encoding.UTF8.GetBytes(payload), 7));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        var turn = await api.StartChatAsync(new ChatRequest("hp1:abc", Guid.NewGuid(), null, "Hi", "en"), CancellationToken.None);
        var frames = new List<SseFrame>();
        await foreach (var frame in turn.Frames!)
        {
            frames.Add(frame);
        }

        turn.Failure.Should().BeNull();
        frames.Select(f => f.Event).Should().Equal("conversation.started", "message.delta", "message.delta", "done");
        frames[1].Data.GetProperty("text").GetString().Should().Be("Hel");
        var body = JsonDocument.Parse(http.Requests.Single().Body).RootElement;
        body.GetProperty("ownerRef").GetString().Should().Be("hp1:abc");
        body.GetProperty("message").GetString().Should().Be("Hi");
        body.GetProperty("locale").GetString().Should().Be("en");
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired, "BUDGET_EXCEEDED")]
    [InlineData(HttpStatusCode.PaymentRequired, "SITES_OWNER_PAUSED")]
    [InlineData(HttpStatusCode.NotFound, "CONVERSATION_NOT_FOUND")]
    [InlineData(HttpStatusCode.BadGateway, "SITES_UPSTREAM_FAILED")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "AI_UNAVAILABLE")]
    public async Task A_refusal_before_the_stream_is_a_typed_failure(HttpStatusCode status, string code)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/internal/sites/chat", status, $"{{\"type\":\"{code}\",\"detail\":\"{Key}\"}}");

        var turn = await api.StartChatAsync(new ChatRequest("hp1:abc", Guid.NewGuid(), null, "Hi", null), CancellationToken.None);

        turn.Frames.Should().BeNull();
        turn.Failure!.Code.Should().Be(code);
        turn.Failure.Status.Should().Be((int)status);
        turn.Failure.Message.Should().NotContain(Key);
    }

    [Fact]
    public async Task Cancelling_the_caller_cancels_the_upstream_request()
    {
        var (api, http) = Create();
        var seenCancel = new TaskCompletionSource();
        http.On(HttpMethod.Post, "/internal/sites/chat", async (_, ct) =>
        {
            ct.Register(() => seenCancel.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var caller = new CancellationTokenSource();

        var start = api.StartChatAsync(new ChatRequest("hp1:abc", Guid.NewGuid(), null, "Hi", null), caller.Token);
        await caller.CancelAsync();

        await ((Func<Task>)(() => start)).Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(seenCancel.Task, Task.Delay(2000))).Should().Be(seenCancel.Task);
    }

    /// <summary>A stream that hands out at most a few bytes per read, so frames arrive split.</summary>
    private sealed class TrickleStream(byte[] data, int chunk) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, chunk));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, chunk)], cancellationToken);
    }
}
