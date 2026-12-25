using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary><see cref="AiSitesApi"/>: the AI service <c>/v1/key/sites</c> calls with a client's key, and the chat stream reader.</summary>
public sealed class AiSitesApiTests
{
    /// <summary>The header a client's key travels in.</summary>
    private const string Header = "X-AI-Key";

    /// <summary>A conversation as the AI service answers it, JSON.</summary>
    private const string ConversationJson = "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"running\":false,\"turnStartedAt\":null,\"messages\":[]}";

    /// <summary>The client's key, parsed.</summary>
    private static AiApiKey Key
    {
        get
        {
            AiApiKey.TryParse(Calls.ClientKey, out var key).Should().BeTrue();
            return key!;
        }
    }

    /// <summary>The AI service client over a fake upstream.</summary>
    /// <param name="timeout">The upstream timeout, or null for the default.</param>
    /// <param name="time">The clock the chat stream's idle limit runs on, or null for the real one.</param>
    /// <returns>The client and the upstream it calls.</returns>
    private static (AiSitesApi Api, FakeHttp Http) Create(TimeSpan? timeout = null, TimeProvider? time = null)
    {
        var http = new FakeHttp();
        return (new AiSitesApi(http, new UpstreamEndpoint(new Uri("https://ai.example.test"), null, timeout ?? TimeSpan.FromSeconds(20)), time ?? TimeProvider.System), http);
    }

    /// <summary>The reachability check sends no key and is satisfied by the 401 the key routes give to that.</summary>
    [Fact]
    public async Task The_reachability_check_sends_no_key_and_expects_to_be_refused()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.Unauthorized, "{\"type\":\"AI_KEY_MISSING\"}");

        await api.CheckAccessAsync(CancellationToken.None);

        var request = http.Requests.Should().ContainSingle().Which;
        request.PathAndQuery.Should().Contain("ownerRef=status-check%3Aprobe");
        request.Headers.Should().NotContainKey(Header).And.NotContainKey("X-Service-Key");
    }

    /// <summary>The reachability check fails for any answer but 401, so the status line reports it.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task The_reachability_check_fails_for_any_other_answer(HttpStatusCode status)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/v1/key/sites/conversations/", status, "{}");

        var act = () => api.CheckAccessAsync(CancellationToken.None);

        await act.Should().ThrowAsync<UpstreamException>();
    }

    /// <summary>A key is taken on 404, refused on 401 and 403, and unchecked on anything else.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    /// <param name="accepted">Whether the key is accepted.</param>
    /// <param name="refusedCode">The code of a refusal, or null when the answer refuses nothing.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, true, null)]
    [InlineData(HttpStatusCode.Unauthorized, false, "AI_KEY_INVALID")]
    [InlineData(HttpStatusCode.Forbidden, false, "AI_KEY_OWNER_FORBIDDEN")]
    [InlineData(HttpStatusCode.OK, false, null)]
    [InlineData(HttpStatusCode.TooManyRequests, false, null)]
    [InlineData(HttpStatusCode.InternalServerError, false, null)]
    public async Task The_key_check_tells_accepted_refused_and_unchecked_apart(HttpStatusCode status, bool accepted, string? refusedCode)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/v1/key/sites/conversations/", status, refusedCode is null ? "{}" : $"{{\"type\":\"{refusedCode}\"}}");

        var verdict = await api.CheckKeyAsync(Key, "HP1:abc", CancellationToken.None);

        verdict.Accepted.Should().Be(accepted);
        verdict.RefusedCode.Should().Be(refusedCode);
        var request = http.Requests.Should().ContainSingle().Which;
        request.PathAndQuery.Should().Contain("ownerRef=hp1%3Aabc&siteId=");
        request.Headers[Header].Should().Be(Calls.ClientKey);
    }

    /// <summary>The chat and the conversation reads carry the client's key on the key routes, with the normalised owner.</summary>
    [Fact]
    public async Task The_chat_and_conversation_reads_carry_the_clients_key_on_the_key_routes()
    {
        var (api, http) = Create();
        var siteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");
        var conversationId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) =>
        {
            var content = new StringContent("event: done\ndata: {}\n\n", Encoding.UTF8);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        http.On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.OK, ConversationJson);

        await api.StartChatAsync(Key, new ChatInstruction("hp1:abc", siteId, null, "Hi", "en"), CancellationToken.None);
        await api.GetConversationAsync(Key, "HP1:abc", siteId, conversationId, CancellationToken.None);

        http.Requests.Should().HaveCount(2).And.OnlyContain(request =>
            request.Headers[Header] == Calls.ClientKey && !request.Headers.ContainsKey("X-Service-Key"));
        http.Requests[1].PathAndQuery.Should().Be($"/v1/key/sites/conversations/{conversationId}?ownerRef=hp1%3Aabc&siteId={siteId}");
    }

    /// <summary>A conversation the service does not know reads as null.</summary>
    [Fact]
    public async Task An_unknown_conversation_reads_as_null()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.NotFound, "{\"type\":\"CONVERSATION_NOT_FOUND\"}");

        (await api.GetConversationAsync(Key, "hp1:abc", Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None)).Should().BeNull();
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
        http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) =>
        {
            var content = new StreamContent(new TrickleStream(Encoding.UTF8.GetBytes(payload), 7, () => time.Advance(TimeSpan.FromMilliseconds(40))));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var turn = await api.StartChatAsync(Key, new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "en"), CancellationToken.None);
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
        http.On(HttpMethod.Post, "/v1/key/sites/chat", status, $"{{\"type\":\"{code}\",\"detail\":\"{Calls.ClientKey}\"}}");

        var turn = await api.StartChatAsync(Key, new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", null), CancellationToken.None);

        turn.Frames.Should().BeNull();
        turn.Failure!.Code.Should().Be(code);
        turn.Failure.Status.Should().Be((int)status);
        turn.Failure.Message.Should().NotContain(Calls.ClientKey);
    }

    /// <summary>Cancelling the caller cancels the upstream request.</summary>
    [Fact]
    public async Task Cancelling_the_caller_cancels_the_upstream_request()
    {
        var (api, http) = Create();
        var seenCancel = new TaskCompletionSource();
        http.On(HttpMethod.Post, "/v1/key/sites/chat", async (_, ct) =>
        {
            ct.Register(() => seenCancel.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var caller = new CancellationTokenSource();

        var start = api.StartChatAsync(Key, new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", null), caller.Token);
        await caller.CancelAsync();

        await ((Func<Task>)(() => start)).Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(seenCancel.Task, Task.Delay(2000))).Should().Be(seenCancel.Task);
    }

    /// <summary>A chat whose headers do not arrive within the time limit is an UpstreamException marked as a timeout.</summary>
    [Fact]
    public async Task A_chat_whose_headers_do_not_arrive_in_time_is_a_timeout()
    {
        var (api, http) = Create(TimeSpan.FromMilliseconds(100));
        http.On(HttpMethod.Post, "/v1/key/sites/chat", async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var start = () => api.StartChatAsync(Key, new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "hy"), CancellationToken.None);

        var thrown = (await start.Should().ThrowAsync<UpstreamException>()).Which;
        thrown.IsTimeout.Should().BeTrue();
        thrown.Code.Should().Be(UpstreamErrorCodes.Timeout);
    }

    /// <summary>A refusal's failure message names the service and the code only.</summary>
    [Fact]
    public async Task A_refusal_message_names_the_service_and_the_code_only()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/v1/key/sites/chat", HttpStatusCode.PaymentRequired, "{\"type\":\"BUDGET_EXCEEDED\",\"detail\":\"secret text\"}");

        var turn = await api.StartChatAsync(Key, new ChatInstruction("hp1:abc", Guid.NewGuid(), null, "Hi", "ru"), CancellationToken.None);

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
