using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary><c>chat.send</c>, <c>chat.history</c> and <c>chat.reset</c>.</summary>
public sealed class ChatRoutesTests
{
    /// <summary>A client world with a connected panel whose live service already has a ready site, which the site service answers.</summary>
    /// <returns>The prepared world.</returns>
    private static Calls WithSite()
    {
        var world = new Calls().Connect();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson());
        return world;
    }

    /// <summary>An upstream 200 answer carrying an event stream.</summary>
    /// <param name="payload">The raw SSE frames the stream holds.</param>
    /// <returns>The response, typed <c>text/event-stream</c>.</returns>
    private static HttpResponseMessage Sse(string payload)
    {
        var content = new StringContent(payload, Encoding.UTF8);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Asserts a reply is a stream and hands out its events.</summary>
    /// <param name="reply">The plugin's reply to a chat call.</param>
    /// <returns>The reply's events, unread.</returns>
    private static IAsyncEnumerable<PluginEvent> StreamOf(PluginReply reply)
    {
        reply.Kind.Should().Be(PluginReplyKind.Stream);
        return reply.Events!;
    }

    /// <summary>Reads every event of a streamed reply to the end.</summary>
    /// <param name="reply">The plugin's reply to a chat call.</param>
    /// <returns>The events, in the order they were streamed.</returns>
    private static async Task<List<PluginEvent>> EventsAsync(PluginReply reply)
    {
        var events = new List<PluginEvent>();
        await foreach (var item in StreamOf(reply))
        {
            events.Add(item);
        }

        return events;
    }

    /// <summary>A turn streams keeps the conversation and stores both messages.</summary>
    [Fact]
    public async Task A_turn_streams_keeps_the_conversation_and_stores_both_messages()
    {
        var world = WithSite();
        var conversation = Guid.NewGuid();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            $"event: conversation.started\ndata: {{\"conversationId\":\"{conversation}\"}}\n\nevent: message.delta\ndata: {{\"text\":\"Hi \"}}\n\nevent: message.delta\ndata: {{\"text\":\"there\"}}\n\nevent: done\ndata: {{}}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Rename my site" }));

        events.Select(e => e.Name).Should().Equal("delta", "delta");
        world.Store.Json("conv:10").GetProperty("conversationId").GetGuid().Should().Be(conversation);
        var history = Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory));
        history.EnumerateArray().Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}")
            .Should().Equal("user:Rename my site", "assistant:Hi there");
        var sent = JsonDocument.Parse(world.Http.Requests.Single(r => r.Url.AbsolutePath == "/v1/key/sites/chat").Body).RootElement;
        sent.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
        sent.GetProperty("siteId").GetGuid().Should().Be(Calls.SiteId);
    }

    /// <summary>A world whose site, after the turn, holds a new version 4 in the given state.</summary>
    /// <param name="status">The version's status.</param>
    /// <param name="release">The version's release, or null.</param>
    /// <param name="preview">The release live on the preview after the turn.</param>
    /// <param name="report">The check report as JSON.</param>
    /// <param name="claim">What the model says about it.</param>
    /// <returns>The world.</returns>
    private static Calls WithNewVersion(string status, string? release, string preview, string report, string claim)
    {
        var world = WithSite();
        var reads = 0;
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", (_, _) => Task.FromResult(FakeHttp.Json(
            HttpStatusCode.OK,
            Interlocked.Increment(ref reads) == 1
                ? world.SiteJson()
                : world.SiteJson(preview).Replace("\"lastVersionNumber\":3", "\"lastVersionNumber\":4", StringComparison.Ordinal).Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r2\"", StringComparison.Ordinal))));
        var releaseJson = release is null ? "null" : $"\"{release}\"";
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK, $$"""
            {"items":[{"number":4,"message":"m","status":"{{status}}","releaseId":{{releaseJson}},"createdAt":"2026-11-01T00:00:00Z","checkReport":{{report}}},
                      {"number":2,"message":"m","status":"Built","releaseId":"r2","createdAt":"2026-10-01T00:00:00Z"}],
             "totalCount":2,"pageNumber":1,"pageSize":100}
            """);
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: tool.call\ndata: {\"tool\":\"check_version\"}\n\nevent: tool.result\ndata: {\"tool\":\"check_version\",\"ok\":true}\n\n" +
            $"event: message.delta\ndata: {{\"text\":\"{claim}\"}}\n\nevent: done\ndata: {{}}\n\n")));
        return world;
    }

    /// <summary>A version on the preview closes the turn with a ready card naming the live version, with Publish and Undo.</summary>
    [Fact]
    public async Task A_version_on_the_preview_closes_the_turn_with_a_ready_card()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a gallery" }));

        events.Select(e => e.Name).Should().Equal("step", "step", "delta", "result");
        var card = events.Last().Json();
        card.GetProperty("tone").GetString().Should().Be("success");
        card.GetProperty("title").GetString().Should().Be("Version 4 is ready to review");
        card.GetProperty("text").GetString().Should().Be("m. Your live site still shows version 2.");
        card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("route").GetProperty("path").GetString())
            .Should().Equal(RouteTemplates.SitePublish, RouteTemplates.SiteUndo);
        card.GetProperty("actions")[0].GetProperty("label").GetString().Should().Be("Publish version 4");
        card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("body").GetProperty("expectedVersion").GetInt32()).Should().Equal(4, 4);
    }

    /// <summary>What a turn charged comes from its usage report, and the check summary from the version's report.</summary>
    [Fact]
    public async Task A_card_says_what_the_turn_charged_and_how_many_checks_passed()
    {
        var world = WithNewVersion("Built", "r4", "r4", """{"checks":[{"name":"tests","ok":true},{"name":"phpstan","ok":true}]}""", "Done.");
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: usage\ndata: {\"chargedCredits\":3.5,\"remainingCredits\":90}\n\nevent: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a gallery" }));

        var card = events.Last().Json();
        card.GetProperty("text").GetString().Should().EndWith("3.5 credits charged.");
        card.GetProperty("details").EnumerateArray().Select(line => line.GetString()).Should().Equal("Checks passed: 2 of 2");
    }

    /// <summary>Publish and Undo start a deployment that runs on after their reply, so each names when it has ended.</summary>
    [Fact]
    public async Task A_cards_actions_name_when_their_deployment_ended()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();

        card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("until").GetProperty("field").GetString())
            .Should().Equal("publishState", "previewState");
    }

    /// <summary>
    /// A card stays in the conversation after what it offers has changed, so each button is on offer only while the state
    /// still names the card's own version: Publish while that version is the one to publish, Undo while it is on the preview.
    /// </summary>
    [Fact]
    public async Task A_cards_buttons_are_on_offer_only_while_the_state_still_names_their_version()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();

        var conditions = card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("visibleWhen")).ToList();
        conditions.Select(c => c.GetProperty("field").GetString()).Should().Equal(BuilderStateFields.PublishVersion, BuilderStateFields.PreviewVersion);
        conditions.Select(c => c.GetProperty("route").GetProperty("path").GetString()).Should().OnlyContain(path => path == RouteTemplates.SiteState);
        conditions.Select(c => c.GetProperty("route").GetProperty("method").GetString()).Should().OnlyContain(method => method == "get");
        conditions.Select(c => c.GetProperty("equalsAny").EnumerateArray().Select(v => v.GetInt32()).ToList()).Should().AllSatisfy(values => values.Should().Equal(4));
    }

    /// <summary>
    /// The card hands the chat block the whole of each action's <c>until</c> as the block reads it: the state route, the
    /// field of that action's deployment, and the words that mean the deployment ended.
    /// </summary>
    [Fact]
    public async Task A_cards_until_is_the_state_route_a_field_and_the_words_that_end_the_deployment()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();

        var untils = card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("until")).ToList();
        untils.Should().HaveCount(2);
        untils.Select(u => u.GetProperty("route").GetProperty("method").GetString()).Should().OnlyContain(method => method == "get");
        untils.Select(u => u.GetProperty("route").GetProperty("path").GetString()).Should().OnlyContain(path => path == RouteTemplates.SiteState);
        untils.Select(u => u.GetProperty("field").GetString()).Should().Equal(BuilderStateFields.PublishState, BuilderStateFields.PreviewState);
        untils.Select(u => u.GetProperty("equalsAny").EnumerateArray().Select(v => v.GetString()).ToList())
            .Should().AllSatisfy(values => values.Should().Equal("done", "failed"));
    }

    /// <summary>
    /// The card is drawn only once the preview holds its version, so the state the page reads when it draws the card
    /// already names that version and Publish is not hidden at draw time: the ready card is built from the site read after
    /// the turn, and only when the version's release is the one live on the preview.
    /// </summary>
    [Fact]
    public async Task A_ready_card_is_drawn_only_once_the_state_names_its_version()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r4", HttpStatusCode.OK, """{"number":4,"status":"Built","releaseId":"r4","createdAt":"2026-11-01T00:00:00Z"}""");
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r2", HttpStatusCode.OK, """{"number":2,"status":"Built","releaseId":"r2","createdAt":"2026-10-01T00:00:00Z"}""");
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/deployments", HttpStatusCode.OK, """{"items":[],"totalCount":0,"pageNumber":1,"pageSize":1}""");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();
        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        var offered = card.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("body").GetProperty("expectedVersion").GetInt32()).Distinct().Single();
        state.GetProperty(BuilderStateFields.PublishVersion).GetInt32().Should().Be(offered);
        state.GetProperty(BuilderStateFields.PreviewVersion).GetInt32().Should().Be(offered);
    }

    /// <summary>A version whose release has not reached the preview gets a card with no button, never a Publish the state would hide.</summary>
    [Fact]
    public async Task A_version_still_on_its_way_to_the_preview_is_drawn_with_no_buttons()
    {
        var world = WithNewVersion("Built", "r4", "r3", "null", "Done.");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();

        card.GetProperty("tone").GetString().Should().Be("warning");
        card.GetProperty("actions").GetArrayLength().Should().Be(0);
    }

    /// <summary>A failed card's Try again is not about a version, so it stays on offer.</summary>
    [Fact]
    public async Task A_failed_cards_retry_has_no_condition()
    {
        var world = WithNewVersion("Failed", null, "r3", """{"ok":false,"checks":[{"ok":false,"name":"site-json"}]}""", "All done");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Single(e => e.Name == "result").Json();

        card.GetProperty("actions")[0].TryGetProperty("visibleWhen", out _).Should().BeFalse();
    }

    /// <summary>A turn that reported no charge says nothing about credits rather than a made-up zero.</summary>
    [Fact]
    public async Task A_card_never_invents_a_charge()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "Done.");

        var card = (await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "x" }))).Last().Json();

        card.GetProperty("text").GetString().Should().NotContain("credits charged");
        card.GetProperty("details").GetArrayLength().Should().Be(0);
    }

    /// <summary>A failed version says so with its reason even when the model claims success, in the card, the step and the history.</summary>
    [Fact]
    public async Task A_failed_version_shows_failure_whatever_the_model_claims()
    {
        var world = WithNewVersion("Failed", null, "r3", """{"ok":false,"checks":[{"ok":true,"name":"php-lint"},{"ok":false,"name":"site-json","errors":["/home/secret/path"]}]}""", "All done, it works!");

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a tagline" }));

        var card = events.Single(e => e.Name == "result").Json();
        card.GetProperty("tone").GetString().Should().Be("danger");
        card.GetProperty("title").GetString().Should().Be("Version 4 was not applied");
        card.GetProperty("text").GetString().Should().Contain("page data was not valid").And.Contain("did not change").And.NotContain("/home");
        var retry = card.GetProperty("actions").EnumerateArray().Single();
        retry.GetProperty("resend").GetBoolean().Should().BeTrue();
        retry.TryGetProperty("route", out _).Should().BeFalse();
        var step = events.Last(e => e.Name == "step").Json();
        step.GetProperty("id").GetString().Should().Be("checking");
        step.GetProperty("state").GetString().Should().Be("failed");
        var history = Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory));
        history[1].GetProperty("text").GetString().Should().Contain("Version 4 was not applied");
    }

    /// <summary>A checked version that never reached the preview is a warning, not a success.</summary>
    [Fact]
    public async Task A_version_that_did_not_reach_the_preview_is_a_warning()
    {
        var world = WithNewVersion("Checked", null, "r3", "null", "Done.");

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a gallery" }));

        var card = events.Single(e => e.Name == "result").Json();
        card.GetProperty("tone").GetString().Should().Be("warning");
        card.GetProperty("title").GetString().Should().Be("Version 4 is not on the preview");
    }

    /// <summary>A turn that made no version shows no card.</summary>
    [Fact]
    public async Task A_turn_without_a_new_version_shows_no_card()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: message.delta\ndata: {\"text\":\"Which colour?\"}\n\nevent: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Change the colour" }));

        events.Select(e => e.Name).Should().Equal("delta");
    }

    /// <summary>A failed read after the turn says the result is not known, never success.</summary>
    [Fact]
    public async Task A_failed_read_after_the_turn_says_the_result_is_not_known()
    {
        var world = WithSite();
        var reads = 0;
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", (_, _) => Task.FromResult(
            Interlocked.Increment(ref reads) == 1 ? FakeHttp.Json(HttpStatusCode.OK, world.SiteJson()) : FakeHttp.Json(HttpStatusCode.BadGateway, "{}")));
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse("event: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single(e => e.Name == "result").Json().GetProperty("tone").GetString().Should().Be("warning");
    }

    /// <summary>A silent wait for the next frame yields keep-alives and still delivers the frame, read once.</summary>
    [Fact]
    public async Task A_silent_wait_yields_keep_alives_and_then_the_frame()
    {
        static async IAsyncEnumerable<SseFrame> Slow()
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            yield return new SseFrame("done", JsonDocument.Parse("{}").RootElement);
        }

        var seen = new List<SseFrame?>();
        await foreach (var frame in ChatRoutes.WithKeepAliveAsync(Slow(), TimeSpan.FromMilliseconds(20), CancellationToken.None))
        {
            seen.Add(frame);
        }

        seen.Should().HaveCountGreaterThan(1);
        seen.Last()!.Event.Should().Be("done");
        seen.Count(frame => frame is not null).Should().Be(1);
    }

    /// <summary>A long answer streams without waiting for the end.</summary>
    [Fact]
    public async Task A_long_answer_streams_without_waiting_for_the_end()
    {
        var world = WithSite();
        var release = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) =>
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

        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Write a lot" });
        await using var events = StreamOf(reply).GetAsyncEnumerator();

        (await events.MoveNextAsync()).Should().BeTrue();
        events.Current.Json().GetProperty("text").GetString().Should().Be("first");
        release.SetResult();
        var count = 1;
        while (await events.MoveNextAsync())
        {
            count++;
        }

        count.Should().Be(2001, "the first delta, 2000 more and nothing for the end: the stream ending is the end of the turn");
    }

    /// <summary>An empty or too long message is 400.</summary>
    /// <param name="message">The message the client sends.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_or_too_long_message_is_400(string message)
    {
        var world = WithSite();

        Calls.Problem(await world.ClientAsync(HostRoutes.ChatSend, new { message }), HttpStatusCode.BadRequest);
        Calls.Problem(await world.ClientAsync(HostRoutes.ChatSend, new { message = new string('a', 8001) }), HttpStatusCode.BadRequest);
    }

    /// <summary>A refusal before the stream is one message event and keeps nothing, so no unanswered request stays in the history.</summary>
    /// <param name="code">The refusal code the AI service answers before streaming.</param>
    /// <param name="expected">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("BUDGET_EXCEEDED", "contact support")]
    [InlineData("PANEL_CLIENT_CREDITS_EXHAUSTED", "credits are not enough")]
    [InlineData("SITES_OWNER_PAUSED", "paused")]
    public async Task A_refusal_before_the_stream_is_one_message_event_and_keeps_nothing(string code, string expected)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", HttpStatusCode.PaymentRequired, $"{{\"type\":\"{code}\"}}");

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        var only = events.Should().ContainSingle().Which;
        only.Name.Should().Be("message");
        only.Json().GetProperty("text").GetString().Should().Contain(expected);
        world.Store.Values.Should().NotContainKey("chat:10");
    }

    /// <summary>A message refused twice is never kept, and kept once when a later turn is taken.</summary>
    [Fact]
    public async Task A_message_refused_twice_is_never_kept_and_kept_once_when_a_later_turn_is_taken()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", HttpStatusCode.PaymentRequired, "{\"type\":\"BUDGET_EXCEEDED\"}");

        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));
        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));
        world.Store.Values.Should().NotContainKey("chat:10");

        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse("event: message.delta\ndata: {\"text\":\"Hello\"}\n\nevent: done\ndata: {}\n\n")));
        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        var history = Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory));
        history.EnumerateArray().Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}")
            .Should().Equal("user:Hi", "assistant:Hello");
    }

    /// <summary>The history shows a run of the same user message once.</summary>
    [Fact]
    public async Task The_history_shows_a_run_of_the_same_user_message_once()
    {
        var world = WithSite();
        world.Store.Values["chat:10"] = JsonSerializer.Serialize(new[]
        {
            new { role = "user", text = "Hi" }, new { role = "user", text = "Hi" }, new { role = "assistant", text = "Hello" },
            new { role = "user", text = "Hi" },
        });

        var history = Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory));

        history.EnumerateArray().Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}")
            .Should().Equal("user:Hi", "assistant:Hello", "user:Hi");
    }

    /// <summary>An unknown conversation is forgotten and the turn retried once as new.</summary>
    [Fact]
    public async Task An_unknown_conversation_is_forgotten_and_the_turn_retried_once_as_new()
    {
        var world = WithSite();
        world.Store.Values["conv:10"] = JsonSerializer.Serialize(new { conversationId = Guid.NewGuid() });
        var calls = 0;
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (request, _) => Task.FromResult(++calls == 1
            ? FakeHttp.Json(HttpStatusCode.NotFound, "{\"type\":\"CONVERSATION_NOT_FOUND\"}")
            : Sse("event: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Should().BeEmpty();
        calls.Should().Be(2);
        JsonDocument.Parse(world.Http.Requests.Last(r => r.Url.AbsolutePath == "/v1/key/sites/chat").Body).RootElement.TryGetProperty("conversationId", out _).Should().BeFalse();
        world.Store.Values.Should().NotContainKey("conv:10");
    }

    /// <summary>Without a connected panel the client reads a neutral sentence, and nothing reaches the AI service.</summary>
    [Fact]
    public async Task Without_a_connected_panel_the_client_reads_that_the_ai_is_unavailable()
    {
        var world = WithSite();
        world.AdminStore.Values.Remove(PanelStore.ConnectionKey);

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single().Json().GetProperty("text").GetString().Should().Be(Texts.Get(TextKeys.ChatSupport, "en"));
        world.Http.Requests.Should().NotContain(r => r.Url.AbsolutePath.StartsWith("/v1/key/", StringComparison.Ordinal));
        world.Store.Values.Should().NotContainKey("chat:10");
    }

    /// <summary>A turn is sent with the owner's panel key for this client's owner, whatever the request names.</summary>
    [Fact]
    public async Task A_turn_is_sent_with_the_panel_key_whatever_the_request_names()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse("event: done\ndata: {}\n\n")));

        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi", key = "aik_from-the-request", ownerRef = "hp1:someone-else" }));

        var sent = world.Http.Requests.Single(r => r.Url.AbsolutePath == "/v1/key/sites/chat");
        sent.Headers["X-AI-Key"].Should().Be(Calls.PanelKey);
        JsonDocument.Parse(sent.Body).RootElement.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
    }

    /// <summary>The key a client stored with an earlier version is deleted on their first message.</summary>
    [Fact]
    public async Task A_clients_old_stored_key_is_deleted_on_first_use()
    {
        var world = WithSite();
        world.Store.Values[ClientCredits.OldKeyRecord] = "{}";
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse("event: done\ndata: {}\n\n")));

        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        world.Store.Values.Should().NotContainKey(ClientCredits.OldKeyRecord);
    }

    /// <summary>The client out of credits is sent to buy more; the owner out of credits reads a neutral sentence.</summary>
    /// <param name="code">The AI service's code.</param>
    /// <param name="duringTheTurn">Whether the refusal arrives as a frame of the stream.</param>
    /// <param name="text">The sentence expected.</param>
    [Theory]
    [InlineData("PANEL_CLIENT_CREDITS_EXHAUSTED", false, TextKeys.ChatNoCredits)]
    [InlineData("PANEL_CLIENT_CREDITS_EXHAUSTED", true, TextKeys.ChatNoCredits)]
    [InlineData("BUDGET_EXCEEDED", false, TextKeys.ChatSupport)]
    [InlineData("BUDGET_EXCEEDED", true, TextKeys.ChatSupport)]
    public async Task Running_out_of_credits_says_whose_move_it_is(string code, bool duringTheTurn, string text)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(duringTheTurn
            ? Sse($"event: error\ndata: {{\"code\":\"{code}\"}}\n\n")
            : FakeHttp.Json(HttpStatusCode.PaymentRequired, $"{{\"type\":\"{code}\"}}")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single().Json().GetProperty("text").GetString().Should().Be(Texts.Get(text, "en"));
    }

    /// <summary>A refused panel key is the operator's problem: the client reads a neutral sentence and the log an error.</summary>
    /// <param name="status">The status of the refusal.</param>
    /// <param name="code">The error code of the refusal.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_INVALID")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED")]
    [InlineData(HttpStatusCode.Forbidden, "AI_KEY_OWNER_FORBIDDEN")]
    public async Task A_refused_panel_key_reads_as_unavailable(HttpStatusCode status, string code)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", status, $"{{\"type\":\"{code}\"}}");

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single().Json().GetProperty("text").GetString().Should().Be(Texts.Get(TextKeys.ChatSupport, "en"));
        string.Join("\n", world.Logs.Lines).Should().Contain(code).And.NotContain(Calls.PanelKey);
    }

    /// <summary>A turn the AI stops part way for lack of credits says so after what the AI wrote, and the kept answer says it too (#84).</summary>
    [Fact]
    public async Task A_turn_stopped_for_lack_of_credits_says_so()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: message.delta\ndata: {\"text\":\"I read the site.\"}\n\nevent: done\ndata: {\"stopReason\":\"credits_exhausted\"}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Should().HaveCount(2);
        events[1].Name.Should().Be("issue");
        events[1].Json().GetProperty("text").GetString().Should().Be(Texts.Get(TextKeys.ChatCreditsShort, "en"));
        var kept = (await HistoryLinesAsync(world))[^1];
        kept.Should().StartWith("assistant:I read the site.").And.Contain(Texts.Get(TextKeys.ChatCreditsShort, "en"));
    }

    /// <summary>A turn that ends in any other way adds no sentence about credits.</summary>
    [Fact]
    public async Task A_turn_that_ends_normally_says_nothing_about_credits()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: message.delta\ndata: {\"text\":\"Hello.\"}\n\nevent: done\ndata: {\"stopReason\":\"end_turn\"}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single().Json().GetProperty("text").GetString().Should().Be("Hello.");
    }

    /// <summary>Without a site the client is told to create one.</summary>
    [Fact]
    public async Task Without_a_site_the_client_is_told_to_create_one()
    {
        var world = new Calls().Connect();

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Single().Name.Should().Be("message");
    }

    /// <summary>Leaving before the AI answers cancels the turn.</summary>
    [Fact]
    public async Task Leaving_before_the_ai_answers_cancels_the_turn()
    {
        var world = WithSite();
        var cancelled = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", async (_, ct) =>
        {
            ct.Register(() => cancelled.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return Sse(string.Empty);
        });
        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" });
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

    /// <summary>An unread stream starts no turn and keeps no message.</summary>
    [Fact]
    public async Task An_unread_stream_starts_no_turn_and_keeps_no_message()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse("event: done\ndata: {}\n\n")));

        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" });

        reply.Kind.Should().Be(PluginReplyKind.Stream);
        world.Http.Requests.Should().NotContain(request => request.PathAndQuery.Contains("/v1/key/sites/chat", StringComparison.Ordinal));
        world.Store.Values.Should().NotContainKey("chat:10");
    }

    /// <summary>Leaving the stream cancels the turn even after the request token is spent.</summary>
    [Fact]
    public async Task Leaving_the_stream_cancels_the_turn_even_after_the_request_token_is_spent()
    {
        var world = WithSite();
        var cancelled = new TaskCompletionSource();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", async (_, _) =>
        {
            var pipe = new System.IO.Pipelines.Pipe();
            await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes("event: message.delta\ndata: {\"text\":\"first\"}\n\n"));
            var content = new StreamContent(new ObservedStream(pipe.Reader.AsStream(), cancelled));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" });
        using var leave = new CancellationTokenSource();
        await using var events = StreamOf(reply).GetAsyncEnumerator(leave.Token);

        (await events.MoveNextAsync()).Should().BeTrue();
        var next = events.MoveNextAsync().AsTask();
        await leave.CancelAsync();

        await next.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
        (await Task.WhenAny(cancelled.Task, Task.Delay(3000))).Should().Be(cancelled.Task);
    }

    /// <summary>A stream that reports a read cancelled by its token.</summary>
    /// <param name="inner">The upstream body every read is passed to.</param>
    /// <param name="cancelled">Completed when a read's token is cancelled.</param>
    private sealed class ObservedStream(Stream inner, TaskCompletionSource cancelled) : Stream
    {
        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            using var registration = cancellationToken.Register(() => cancelled.TrySetResult());
            return await inner.ReadAsync(buffer, cancellationToken);
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Flush()
        {
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    /// An AI failure during the turn writes its sentence after the partial answer, sends no host-reserved event, and keeps
    /// the exchange closed in the history, so the next turn does not read as an unanswered request.
    /// </summary>
    [Fact]
    public async Task An_ai_failure_during_the_turn_ends_it_with_a_sentence_and_a_closed_exchange()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: message.delta\ndata: {\"text\":\"Working\"}\n\nevent: error\ndata: {\"code\":\"AI_UNAVAILABLE\",\"message\":\"sk-x\"}\n\nevent: done\ndata: {}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a page" }));

        events.Select(e => e.Name).Should().Equal("delta", "issue");
        events.Last().Json().GetProperty("text").GetString().Should().Contain("temporarily unavailable");
        var history = Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory));
        history.EnumerateArray().Select(m => m.GetProperty("role").GetString()).Should().Equal("user", "assistant");
        history[1].GetProperty("text").GetString().Should().StartWith("Working").And.Contain("temporarily unavailable");
    }

    /// <summary>An AI failure before any answer text replaces the reply with its sentence.</summary>
    [Fact]
    public async Task An_ai_failure_before_any_answer_is_the_whole_reply()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            "event: error\ndata: {\"code\":\"AI_TIMEOUT\"}\n\n")));

        var events = await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }));

        events.Should().ContainSingle().Which.Name.Should().Be("issue");
    }

    /// <summary>Reset forgets the conversation and the history.</summary>
    [Fact]
    public async Task Reset_forgets_the_conversation_and_the_history()
    {
        var world = WithSite();
        world.Store.Values["conv:10"] = JsonSerializer.Serialize(new { conversationId = Guid.NewGuid() });
        world.Store.Values["chat:10"] = JsonSerializer.Serialize(new[] { new { role = "user", text = "Hi" } });

        Calls.Json(await world.ClientAsync(HostRoutes.ChatReset, new { }));

        world.Store.Values.Should().NotContainKey("conv:10").And.NotContainKey("chat:10");
    }

    /// <summary>The path of the AI service's conversation read.</summary>
    private const string ConversationPath = "/v1/key/sites/conversations/";

    /// <summary>A world whose last turn was cut off: the user's message is kept, its answer is not, and the turn is pending.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The conversation.</returns>
    private static Guid CutOff(Calls world)
    {
        var conversation = Guid.NewGuid();
        world.Store.Values["conv:10"] = JsonSerializer.Serialize(new { conversationId = conversation });
        world.Store.Values["chat:10"] = JsonSerializer.Serialize(new[] { new { role = "user", text = "Add a gallery" } });
        world.Store.Values["turn:10"] = JsonSerializer.Serialize(new { lastVersionNumber = 3 });
        return conversation;
    }

    /// <summary>The AI service's answer to the conversation read.</summary>
    /// <param name="conversation">The conversation.</param>
    /// <param name="running">Whether a turn still runs.</param>
    /// <param name="answer">The last assistant message, or null for none.</param>
    /// <param name="partial">Whether that answer was cut short.</param>
    /// <returns>The JSON.</returns>
    private static string ConversationJson(Guid conversation, bool running, string? answer, bool partial = false)
    {
        var messages = new List<object> { new { id = Guid.NewGuid(), role = "user", content = "Add a gallery", partial = false, createdAt = DateTimeOffset.UnixEpoch } };
        if (answer is not null)
        {
            messages.Add(new { id = Guid.NewGuid(), role = "assistant", content = answer, partial, createdAt = DateTimeOffset.UnixEpoch.AddMinutes(1) });
        }

        return JsonSerializer.Serialize(new { id = conversation, running, turnStartedAt = running ? DateTimeOffset.UnixEpoch : (DateTimeOffset?)null, messages });
    }

    /// <summary>The history as <c>role:text</c> lines.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The lines.</returns>
    private static async Task<List<string>> HistoryLinesAsync(Calls world) =>
        Calls.Json(await world.ClientAsync(HostRoutes.ChatHistory)).EnumerateArray()
            .Select(m => $"{m.GetProperty("role").GetString()}:{m.GetProperty("text").GetString()}").ToList();

    /// <summary>While the AI service still runs a cut-off turn, the history ends with a status that is not kept, and the status route says so.</summary>
    [Fact]
    public async Task A_turn_still_running_after_a_reload_shows_a_status_and_keeps_nothing()
    {
        var world = WithSite();
        var conversation = CutOff(world);
        world.Http.On(HttpMethod.Get, ConversationPath, HttpStatusCode.OK, ConversationJson(conversation, true, null));

        var lines = await HistoryLinesAsync(world);

        lines.Should().Equal("user:Add a gallery", "assistant:Still working on your last message. The answer shows here when it is ready.");
        Calls.Json(await world.ClientAsync(HostRoutes.ChatStatus)).GetProperty("running").GetBoolean().Should().BeTrue();
        world.Store.Values.Should().ContainKey("turn:10");
        world.Store.Json("chat:10").GetArrayLength().Should().Be(1);
        var read = world.Http.Requests.First(r => r.Url.AbsolutePath.StartsWith(ConversationPath, StringComparison.Ordinal));
        read.Url.AbsolutePath.Should().Be(ConversationPath + conversation);
        read.Url.Query.Should().Contain($"siteId={Calls.SiteId}").And.Contain("ownerRef=");
    }

    /// <summary>A stream cut off by a reload leaves the turn pending; once the AI service ended it, its answer is kept once.</summary>
    [Fact]
    public async Task A_turn_finished_after_a_reload_adds_its_answer_once()
    {
        var world = WithSite();
        var conversation = Guid.NewGuid();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            $"event: conversation.started\ndata: {{\"conversationId\":\"{conversation}\"}}\n\nevent: message.delta\ndata: {{\"text\":\"Adding\"}}\n\nevent: done\ndata: {{}}\n\n")));

        // The reader leaves after the first word: the host disposes the stream.
        await using (var reader = StreamOf(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a gallery" })).GetAsyncEnumerator())
        {
            (await reader.MoveNextAsync()).Should().BeTrue();
        }

        world.Store.Values.Should().ContainKey("turn:10");
        world.Http.On(HttpMethod.Get, ConversationPath, HttpStatusCode.OK, ConversationJson(conversation, false, "The gallery is on the preview."));

        Calls.Json(await world.ClientAsync(HostRoutes.ChatStatus)).GetProperty("running").GetBoolean().Should().BeFalse();
        var lines = await HistoryLinesAsync(world);
        var again = await HistoryLinesAsync(world);

        lines.Should().Equal("user:Add a gallery", "assistant:The gallery is on the preview.");
        again.Should().Equal(lines);
        world.Store.Values.Should().NotContainKey("turn:10");
        world.Http.Requests.Count(r => r.Url.AbsolutePath.StartsWith(ConversationPath, StringComparison.Ordinal)).Should().Be(1);
    }

    /// <summary>An answer read back carries the result card of the version the turn made, and a cut-short one its failure sentence.</summary>
    [Fact]
    public async Task An_answer_read_back_carries_the_result_card_and_the_failure_sentence()
    {
        var world = WithNewVersion("Built", "r4", "r4", "null", "unused");
        var conversation = CutOff(world);
        world.Http.On(HttpMethod.Get, ConversationPath, HttpStatusCode.OK, ConversationJson(conversation, false, "Added the gallery", partial: true));

        var lines = await HistoryLinesAsync(world);

        lines.Should().HaveCount(2);
        lines[1].Should().StartWith("assistant:Added the gallery\n\nThe AI could not finish this request.")
            .And.Contain("Version 4 is ready to review");
    }

    /// <summary>A stream that ended normally kept the answer and the history neither asks the AI service nor keeps it twice.</summary>
    [Fact]
    public async Task A_turn_whose_stream_completed_is_not_kept_twice()
    {
        var world = WithSite();
        var conversation = Guid.NewGuid();
        world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(Sse(
            $"event: conversation.started\ndata: {{\"conversationId\":\"{conversation}\"}}\n\nevent: message.delta\ndata: {{\"text\":\"Done.\"}}\n\nevent: done\ndata: {{}}\n\n")));
        world.Http.On(HttpMethod.Get, ConversationPath, HttpStatusCode.OK, ConversationJson(conversation, false, "Done."));

        await EventsAsync(await world.ClientAsync(HostRoutes.ChatSend, new { message = "Add a gallery" }));
        var lines = await HistoryLinesAsync(world);

        lines.Should().Equal("user:Add a gallery", "assistant:Done.");
        world.Store.Values.Should().NotContainKey("turn:10");
        world.Http.Requests.Should().NotContain(r => r.Url.AbsolutePath.StartsWith(ConversationPath, StringComparison.Ordinal));
    }

    /// <summary>A stream that ends after a history read already settled its turn does not keep the answer again.</summary>
    [Fact]
    public async Task A_stream_ending_after_the_history_settled_its_turn_keeps_no_second_answer()
    {
        var world = WithSite();
        var conversation = CutOff(world);
        world.Http.On(HttpMethod.Get, ConversationPath, HttpStatusCode.OK, ConversationJson(conversation, false, "Done."));
        await HistoryLinesAsync(world);

        var added = await new SiteLinks(world.Store, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance)
            .AppendAnswerAsync(Calls.Prod, "Done.", CancellationToken.None);

        added.Should().BeFalse();

        (await HistoryLinesAsync(world)).Should().Equal("user:Add a gallery", "assistant:Done.");
    }

    /// <summary>An the AI service without the conversation route (404 or 405) leaves the history exactly as before.</summary>
    /// <param name="status">What the older service answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    public async Task An_older_ai_service_leaves_the_history_as_it_was(HttpStatusCode status)
    {
        var world = WithSite();
        CutOff(world);
        world.Http.On(HttpMethod.Get, ConversationPath, status, "{\"type\":\"NOT_FOUND\"}");

        var lines = await HistoryLinesAsync(world);

        lines.Should().Equal("user:Add a gallery");
        Calls.Json(await world.ClientAsync(HostRoutes.ChatStatus)).GetProperty("running").GetBoolean().Should().BeFalse();
        world.Store.Values.Should().NotContainKey("turn:10");
    }
}
