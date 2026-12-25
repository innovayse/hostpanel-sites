using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Constants;

/// <summary>
/// The chat stream never carries an event name the host reserves (<see cref="HostStreamEventNames"/>, the plugin's
/// documented mirror of the host's <c>PluginStreamEvent</c>): the host refuses such an event and ends every turn with
/// "The plugin could not complete the request".
/// </summary>
public sealed class ChatReservedEventNamesTests
{
    /// <summary>The upstream turns every scenario replays: a plain answer, a staged answer, a mid-turn failure, a failure before any text, a refusal.</summary>
    public static TheoryData<string> Scenarios => new()
    {
        "event: conversation.started\ndata: {\"conversationId\":\"" + Guid.NewGuid() + "\"}\n\nevent: message.delta\ndata: {\"text\":\"Hi\"}\n\nevent: done\ndata: {}\n\n",
        "event: tool.call\ndata: {\"tool\":\"deploy_stage\"}\n\nevent: tool.result\ndata: {\"ok\":true}\n\nevent: usage\ndata: {\"remainingCredits\":5}\n\nevent: done\ndata: {}\n\n",
        "event: message.delta\ndata: {\"text\":\"Hi\"}\n\nevent: error\ndata: {\"code\":\"AI_UNAVAILABLE\"}\n\nevent: done\ndata: {}\n\n",
        "event: tool.result\ndata: {\"code\":\"AI_TOOL_LOOP\"}\n\nevent: error\ndata: {\"code\":\"BUDGET_EXCEEDED\"}\n\n",
        "REFUSE",
    };

    /// <summary>No name the plugin defines for the chat block is one the host reserves.</summary>
    [Fact]
    public void No_chat_event_name_is_reserved_by_the_host()
    {
        ChatEventNames.All.Should().NotContain(name => HostStreamEventNames.Reserved.Contains(name));
        HostStreamEventNames.Reserved.Should().BeEquivalentTo(["error", "done"]);
    }

    /// <summary>A whole chat turn, in every scenario, streams no event with a reserved name.</summary>
    /// <param name="upstream">The raw SSE turn the AI service answers with, or <c>REFUSE</c> for a 402 before the stream.</param>
    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task A_chat_turn_never_streams_a_reserved_event_name(string upstream)
    {
        var world = new Calls().Connect();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson());
        if (upstream == "REFUSE")
        {
            world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", HttpStatusCode.PaymentRequired, "{\"type\":\"BUDGET_EXCEEDED\"}");
        }
        else
        {
            world.Http.On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) =>
            {
                var content = new StringContent(upstream, Encoding.UTF8);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            });
        }

        var names = new List<string?>();
        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" });
        await foreach (PluginEvent item in reply.Events!)
        {
            names.Add(item.Name);
        }

        names.Should().NotBeEmpty().And.OnlyContain(name => name != null && !HostStreamEventNames.Reserved.Contains(name));
    }
}
