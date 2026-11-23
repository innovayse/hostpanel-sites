using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary><see cref="AiSitesApi"/>: the AI service <c>/internal/sites</c> calls and the chat stream reader.</summary>
public sealed class AiSitesApiTests
{
    /// <summary>The AI service service key the client sends.</summary>
    private const string Key = "sk-AI-SECRET";

    /// <summary>A credit grant as the AI service answers it, JSON.</summary>
    private const string GrantJson =
        "{\"externalRef\":\"hp1-inv-7\",\"packageCode\":\"isites.credits\",\"granted\":100,\"spent\":30,\"unspent\":70,\"refunded\":0,\"isRefunded\":false,\"expired\":0}";

    /// <summary>The AI service client over a fake upstream.</summary>
    /// <param name="timeout">The upstream timeout, or null for the default.</param>
    /// <param name="time">The clock the chat stream's idle limit runs on, or null for the real one.</param>
    /// <returns>The client and the upstream it calls.</returns>
    private static (AiSitesApi Api, FakeHttp Http) Create(TimeSpan? timeout = null, TimeProvider? time = null)
    {
        var http = new FakeHttp();
        return (new AiSitesApi(http, new UpstreamEndpoint(new Uri("https://ai.example.test"), Key, timeout ?? TimeSpan.FromSeconds(20)), time ?? TimeProvider.System), http);
    }

    /// <summary>The key check looks up a purchase of a reserved owner, which answers 404, and reads no balance.</summary>
    [Fact]
    public async Task The_key_check_looks_up_a_purchase_of_a_reserved_owner_and_reads_no_balance()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.NotFound, "{\"type\":\"GRANT_NOT_FOUND\"}");

        await api.CheckAccessAsync(CancellationToken.None);

        var request = http.Requests.Should().ContainSingle().Which;
        request.Method.Should().Be(HttpMethod.Get);
        request.PathAndQuery.Should().Be("/internal/sites/credits/status-check:probe/grants/status-check");
        request.Headers["X-Service-Key"].Should().Be(Key);
    }

    /// <summary>The key check fails for a refused key and for a service that fails, so the status line reports it.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task The_key_check_fails_for_a_refused_key_and_for_a_service_that_fails(HttpStatusCode status)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/internal/sites/credits/", status, "{\"type\":\"UNAUTHORIZED\"}");

        var act = () => api.CheckAccessAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<UpstreamException>()).Which.Status.Should().Be((int)status);
    }

    /// <summary>Credit calls send the service key and normalised owners on the documented routes.</summary>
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

    /// <summary>An unknown grant reads as null.</summary>
    [Fact]
    public async Task An_unknown_grant_reads_as_null()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/internal/sites/credits/hp1:abc/grants/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        (await api.GetGrantAsync("hp1:abc", "hp1-inv-1", CancellationToken.None)).Should().BeNull();
    }

    /// <summary>A grant conflict is an UpstreamException with its code.</summary>
    [Fact]
    public async Task A_grant_conflict_is_an_UpstreamException_with_its_code()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/internal/sites/credits/grant", HttpStatusCode.Conflict, "{\"type\":\"CREDIT_GRANT_CONFLICT\",\"status\":409}");

        var thrown = (await ((Func<Task>)(() => api.GrantAsync("hp1:abc", 1, "x", "p", CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be("CREDIT_GRANT_CONFLICT");
    }

    /// <summary>
    /// Chat reads frames split across reads, ignores comments, and is held to the time limit per silence only: the whole
    /// stream takes longer than the limit and still completes. The limit runs on a manual clock that each read moves by a
    /// fixed step, so the outcome is the arithmetic of the steps and never a real delay a loaded machine could stretch.
    /// </summary>
    [Fact]
    public async Task Chat_reads_frames_split_across_reads_ignores_comments_and_has_no_total_limit()
    {
        var limit = TimeSpan.FromMilliseconds(500);
        var time = new ManualTimeProvider();
        var (api, http) = Create(limit, time);
        var payload = ": keep-alive\n\nevent: conversation.started\ndata: {\"conversationId\":\"c-1\"}\n\nevent: message.delta\ndata: {\"text\":\"Hel\"}\n\nevent: message.delta\ndata: {\"text\":\"lo\"}\n\nevent: done\ndata: {}\n\n";
        http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) =>
        {
            var content = new StreamContent(new TrickleStream(Encoding.UTF8.GetBytes(payload), 7, () => time.Advance(TimeSpan.FromMilliseconds(40))));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var turn = await api.StartChatAsync(new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "en"), CancellationToken.None);
        var frames = new List<SseFrame>();
        await foreach (var frame in turn.Frames!)
        {
            frames.Add(frame);
        }

        turn.Failure.Should().BeNull();
        time.Elapsed.Should().BeGreaterThan(limit, "the whole stream must outlast the limit for the test to prove there is no total limit");
        frames.Select(f => f.Event).Should().Equal("conversation.started", "message.delta", "message.delta", "done");
        frames[1].Data.GetProperty("text").GetString().Should().Be("Hel");
        var body = JsonDocument.Parse(http.Requests.Single().Body).RootElement;
        body.GetProperty("ownerRef").GetString().Should().Be("hp1:abc");
        body.GetProperty("message").GetString().Should().Be("Hi");
        body.GetProperty("locale").GetString().Should().Be("en");
    }

    /// <summary>A refusal before the stream is a typed failure.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    /// <param name="code">The error type the AI service answers with.</param>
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

        var turn = await api.StartChatAsync(new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", null), CancellationToken.None);

        turn.Frames.Should().BeNull();
        turn.Failure!.Code.Should().Be(code);
        turn.Failure.Status.Should().Be((int)status);
        turn.Failure.Message.Should().NotContain(Key);
    }

    /// <summary>Cancelling the caller cancels the upstream request.</summary>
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

        var start = api.StartChatAsync(new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", null), caller.Token);
        await caller.CancelAsync();

        await ((Func<Task>)(() => start)).Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(seenCancel.Task, Task.Delay(2000))).Should().Be(seenCancel.Task);
    }

    /// <summary>A chat whose headers do not arrive within the time limit is an UpstreamException marked as a timeout.</summary>
    [Fact]
    public async Task A_chat_whose_headers_do_not_arrive_in_time_is_a_timeout()
    {
        var (api, http) = Create(TimeSpan.FromMilliseconds(100));
        http.On(HttpMethod.Post, "/internal/sites/chat", async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var start = () => api.StartChatAsync(new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "hy"), CancellationToken.None);

        var thrown = (await start.Should().ThrowAsync<UpstreamException>()).Which;
        thrown.IsTimeout.Should().BeTrue();
        thrown.Code.Should().Be(UpstreamErrorCodes.Timeout);
    }

    /// <summary>A refusal's failure message names the service and the code only.</summary>
    [Fact]
    public async Task A_refusal_message_names_the_service_and_the_code_only()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/internal/sites/chat", HttpStatusCode.PaymentRequired, "{\"type\":\"BUDGET_EXCEEDED\",\"detail\":\"secret text\"}");

        var turn = await api.StartChatAsync(new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "ru"), CancellationToken.None);

        turn.Failure!.Message.Should().Be("innovayse-ai refused the turn: BUDGET_EXCEEDED.");
        JsonDocument.Parse(http.Requests.Single().Body).RootElement.GetProperty("locale").GetString().Should().Be("ru");
    }

    /// <summary>A stream that hands out at most a few bytes per read, each after a yield and a step, so frames arrive split.</summary>
    /// <param name="data">The whole body the stream hands out.</param>
    /// <param name="chunk">The most bytes one read returns.</param>
    /// <param name="beforeRead">Runs before each read answers (a test moves its manual clock here), or null.</param>
    private sealed class TrickleStream(byte[] data, int chunk, Action? beforeRead = null) : MemoryStream(data)
    {
        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, chunk));

        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            // A real asynchronous hop, so the reader sees a read that completes later, as a socket's would.
            await Task.Yield();
            beforeRead?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            return await base.ReadAsync(buffer[..Math.Min(buffer.Length, chunk)], cancellationToken);
        }
    }
}
