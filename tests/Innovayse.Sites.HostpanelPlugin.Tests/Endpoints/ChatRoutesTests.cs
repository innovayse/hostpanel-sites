using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Endpoints;

/// <summary><c>chat.send</c>, <c>chat.history</c> and <c>chat.reset</c>.</summary>
public sealed class ChatRoutesTests
{
    private static Calls WithSite()
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, stageServiceId = 13, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson());
        return world;
    }

    private static HttpResponseMessage Sse(string payload)
    {
        var content = new StringContent(payload, Encoding.UTF8);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static IAsyncEnumerable<PluginEvent> StreamOf(PluginReply reply)
    {
        reply.Kind.Should().Be(PluginReplyKind.Stream);
        return reply.Events!;
    }

    private static async Task<List<PluginEvent>> EventsAsync(PluginReply reply)
    {
        var events = new List<PluginEvent>();
        await foreach (var item in StreamOf(reply))
        {
            events.Add(item);
        }

        return events;
    }

    [Fact]
    public async Task A_turn_streams_keeps_the_conversation_and_stores_both_messages()
    {
        var world = WithSite();
        var conversation = Guid.NewGuid();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) => Task.FromResult(Sse(
            $"event: conversation.started\ndata: {{\"conversationId\":\"{conversation}\"}}\n\nevent: message.delta\ndata: {{\"text\":\"Hi \"}}\n\nevent: message.delta\ndata: {{\"text\":\"there\"}}\n\nevent: done\ndata: {{}}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Rename my site" }));

        events.Select(e => e.Name).Should().Equal("delta", "delta", "done");
        world.Store.Json("conv:10").GetProperty("conversationId").GetGuid().Should().Be(conversation);
        var history = Calls.Json(await world.ClientAsync(Routes.ChatHistory));
        history.EnumerateArray().Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}")
            .Should().Equal("user:Rename my site", "assistant:Hi there");
        var sent = JsonDocument.Parse(world.Http.Requests.Single(r => r.Url.AbsolutePath == "/internal/sites/chat").Body).RootElement;
        sent.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
        sent.GetProperty("siteId").GetGuid().Should().Be(Calls.SiteId);
    }

    [Fact]
    public async Task A_turn_that_put_a_version_on_stage_offers_the_preview_link_before_it_ends()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: tool.call\ndata: {\"tool\":\"deploy_stage\"}\n\nevent: tool.result\ndata: {\"ok\":true}\n\n" +
            "event: message.delta\ndata: {\"text\":\"Done.\"}\n\nevent: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Add a gallery" }));

        events.Select(e => e.Name).Should().Equal("status", "delta", "link", "done");
        var link = events.Single(e => e.Name == "link").Json();
        link.GetProperty("text").GetString().Should().Be("Open preview");
        link.GetProperty("url").GetString().Should().Be("http://stage-bakery.example.test/");
    }

    [Fact]
    public async Task A_turn_whose_stage_step_failed_or_did_not_run_offers_no_link()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: tool.call\ndata: {\"tool\":\"deploy_stage\"}\n\nevent: tool.result\ndata: {\"ok\":false}\n\n" +
            "event: tool.call\ndata: {\"tool\":\"write_file\"}\n\nevent: tool.result\ndata: {\"ok\":true}\n\nevent: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Add a gallery" }));

        events.Select(e => e.Name).Should().NotContain("link");
    }

    [Fact]
    public async Task A_long_answer_streams_without_waiting_for_the_end()
    {
        var world = WithSite();
        var release = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) =>
        {
            var pipe = new System.IO.Pipelines.Pipe();
            _ = Task.Run(async () =>
            {
                await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes("event: message.delta\ndata: {\"text\":\"first\"}\n\n"));
                await release.Task;
                var chunk = Encoding.UTF8.GetBytes($"event: message.delta\ndata: {{\"text\":\"{new string('x', 1000)}\"}}\n\n");
                for (var i = 0; i < 2000; i++)
                {
                    await pipe.Writer.WriteAsync(chunk);
                }

                await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes("event: done\ndata: {}\n\n"));
                await pipe.Writer.CompleteAsync();
            });
            var content = new StreamContent(pipe.Reader.AsStream());
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var reply = await world.ClientAsync(Routes.ChatSend, new { message = "Write a lot" });
        await using var events = StreamOf(reply).GetAsyncEnumerator();

        (await events.MoveNextAsync()).Should().BeTrue();
        events.Current.Json().GetProperty("text").GetString().Should().Be("first");
        release.SetResult();
        var count = 1;
        while (await events.MoveNextAsync())
        {
            count++;
        }

        count.Should().Be(2002);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_or_too_long_message_is_400(string message)
    {
        var world = WithSite();

        Calls.Problem(await world.ClientAsync(Routes.ChatSend, new { message }), HttpStatusCode.BadRequest);
        Calls.Problem(await world.ClientAsync(Routes.ChatSend, new { message = new string('a', 8001) }), HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("BUDGET_EXCEEDED", "Not enough")]
    [InlineData("SITES_OWNER_PAUSED", "paused")]
    public async Task A_refusal_before_the_stream_is_one_error_event_and_the_message_is_kept(string code, string expected)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", HttpStatusCode.PaymentRequired, $"{{\"type\":\"{code}\"}}");

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));

        events.Should().ContainSingle().Which.Json().GetProperty("text").GetString().Should().Contain(expected);
        world.Store.Json("chat:10").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task A_message_sent_again_after_a_failed_turn_is_kept_once()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", HttpStatusCode.PaymentRequired, "{\"type\":\"BUDGET_EXCEEDED\"}");

        await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));
        await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));

        world.Store.Json("chat:10").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task The_history_shows_a_run_of_the_same_user_message_once()
    {
        var world = WithSite();
        world.Store.Values["chat:10"] = JsonSerializer.Serialize(new[]
        {
            new { role = "user", text = "Hi" }, new { role = "user", text = "Hi" }, new { role = "assistant", text = "Hello" },
            new { role = "user", text = "Hi" },
        });

        var history = Calls.Json(await world.ClientAsync(Routes.ChatHistory));

        history.EnumerateArray().Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}")
            .Should().Equal("user:Hi", "assistant:Hello", "user:Hi");
    }

    [Fact]
    public async Task An_unknown_conversation_is_forgotten_and_the_turn_retried_once_as_new()
    {
        var world = WithSite();
        world.Store.Values["conv:10"] = JsonSerializer.Serialize(new { conversationId = Guid.NewGuid() });
        var calls = 0;
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (request, _) => Task.FromResult(++calls == 1
            ? FakeHttp.Json(HttpStatusCode.NotFound, "{\"type\":\"CONVERSATION_NOT_FOUND\"}")
            : Sse("event: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));

        events.Select(e => e.Name).Should().Equal("done");
        calls.Should().Be(2);
        JsonDocument.Parse(world.Http.Requests.Last().Body).RootElement.TryGetProperty("conversationId", out _).Should().BeFalse();
        world.Store.Values.Should().NotContainKey("conv:10");
    }

    [Fact]
    public async Task Without_an_active_credits_service_the_client_is_told_to_order_credits()
    {
        var world = WithSite();
        world.Host.Services.RemoveAll(service => service.ProductId == 6);

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));

        events.Single().Json().GetProperty("text").GetString().Should().Contain("https://panel.example.test/store/ai-hosting");
        world.Http.Requests.Should().NotContain(r => r.Url.AbsolutePath == "/internal/sites/chat");
    }

    [Fact]
    public async Task Without_a_site_the_client_is_told_to_create_one()
    {
        var world = new Calls();

        var events = await EventsAsync(await world.ClientAsync(Routes.ChatSend, new { message = "Hi" }));

        events.Single().Name.Should().Be("error");
    }

    [Fact]
    public async Task Leaving_before_the_ai_answers_cancels_the_turn()
    {
        var world = WithSite();
        var cancelled = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", async (_, ct) =>
        {
            ct.Register(() => cancelled.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return Sse(string.Empty);
        });
        var reply = await world.ClientAsync(Routes.ChatSend, new { message = "Hi" });
        using var leave = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var watch = Stopwatch.StartNew();

        var act = async () =>
        {
            await foreach (var item in StreamOf(reply).WithCancellation(leave.Token))
            {
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(cancelled.Task, Task.Delay(3000))).Should().Be(cancelled.Task);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task An_unread_stream_starts_no_turn_and_keeps_no_message()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) => Task.FromResult(Sse("event: done\ndata: {}\n\n")));

        var reply = await world.ClientAsync(Routes.ChatSend, new { message = "Hi" });

        reply.Kind.Should().Be(PluginReplyKind.Stream);
        world.Http.Requests.Should().NotContain(request => request.PathAndQuery.Contains("/internal/sites/chat", StringComparison.Ordinal));
        world.Store.Values.Should().NotContainKey("chat:10");
    }

    [Fact]
    public async Task Leaving_the_stream_cancels_the_turn_even_after_the_request_token_is_spent()
    {
        var world = WithSite();
        var cancelled = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", async (_, _) =>
        {
            var pipe = new System.IO.Pipelines.Pipe();
            await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes("event: message.delta\ndata: {\"text\":\"first\"}\n\n"));
            var content = new StreamContent(new ObservedStream(pipe.Reader.AsStream(), cancelled));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var reply = await world.ClientAsync(Routes.ChatSend, new { message = "Hi" });
        using var leave = new CancellationTokenSource();
        await using var events = StreamOf(reply).GetAsyncEnumerator(leave.Token);

        (await events.MoveNextAsync()).Should().BeTrue();
        var next = events.MoveNextAsync().AsTask();
        await leave.CancelAsync();

        await next.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(cancelled.Task, Task.Delay(3000))).Should().Be(cancelled.Task);
    }

    /// <summary>A stream that reports a read cancelled by its token.</summary>
    private sealed class ObservedStream(Stream inner, TaskCompletionSource cancelled) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            using var registration = cancellationToken.Register(() => cancelled.TrySetResult());
            return await inner.ReadAsync(buffer, cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Reset_forgets_the_conversation_and_the_history()
    {
        var world = WithSite();
        world.Store.Values["conv:10"] = JsonSerializer.Serialize(new { conversationId = Guid.NewGuid() });
        world.Store.Values["chat:10"] = JsonSerializer.Serialize(new[] { new { role = "user", text = "Hi" } });

        Calls.Json(await world.ClientAsync(Routes.ChatReset, new { }));

        world.Store.Values.Should().NotContainKey("conv:10").And.NotContainKey("chat:10");
    }
}
