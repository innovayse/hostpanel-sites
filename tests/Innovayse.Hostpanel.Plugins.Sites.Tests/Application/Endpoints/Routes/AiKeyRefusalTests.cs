using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>
/// A refused AI key (missing, invalid, revoked, expired or issued for another account) is told
/// to the reader in their language in the chat, as is an account out of credits; the key itself is never in a reply.
/// </summary>
public sealed class AiKeyRefusalTests
{
    /// <summary>A client world with a site and a connected AI account, whose key route refuses the turn with the given status and code.</summary>
    /// <param name="status">The status of the refusal.</param>
    /// <param name="code">The error code of the refusal.</param>
    /// <returns>The prepared world.</returns>
    private static Calls Refused(HttpStatusCode status, string code)
    {
        var world = new Calls().Connect();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new
        {
            siteId = Calls.SiteId,
            prodKeyId = Guid.NewGuid(),
            state = "Ready",
            createdAt = DateTimeOffset.UnixEpoch,
        });
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Post, "/v1/key/sites/chat", status, $"{{\"type\":\"{code}\"}}");
        return world;
    }

    /// <summary>A refusal before the chat stream is one message with the key's sentence in the reader's language, and keeps nothing.</summary>
    /// <param name="status">The status of the refusal.</param>
    /// <param name="code">The error code of the refusal.</param>
    /// <param name="language">The reader's language.</param>
    /// <param name="expected">A fragment the sentence must contain.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_MISSING", "en", "No AI key reached")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_INVALID", "en", "AI key is not valid")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED", "en", "AI key was revoked")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_EXPIRED", "en", "AI key has expired")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_MISSING", "ru", "не дошёл")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_INVALID", "ru", "недействителен")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED", "ru", "отозван")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_EXPIRED", "ru", "истёк")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_MISSING", "hy", "չի հասել")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_INVALID", "hy", "վավեր չէ")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED", "hy", "չեղարկվել է")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_EXPIRED", "hy", "ժամկետը լրացել է")]
    [InlineData(HttpStatusCode.PaymentRequired, "BUDGET_EXCEEDED", "en", "out of AI credits")]
    [InlineData(HttpStatusCode.Forbidden, "AI_KEY_OWNER_FORBIDDEN", "en", "issued for another account")]
    [InlineData(HttpStatusCode.TooManyRequests, "HTTP_429", "en", "usage limit")]
    public async Task A_refusal_before_the_chat_stream_is_one_message_in_the_readers_language(
        HttpStatusCode status, string code, string language, string expected)
    {
        var world = Refused(status, code);

        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hi" }, language: language);

        reply.Kind.Should().Be(PluginReplyKind.Stream);
        var events = new List<PluginEvent>();
        await foreach (var item in reply.Events!)
        {
            events.Add(item);
        }

        var only = events.Should().ContainSingle().Which;
        only.Json().GetProperty("text").GetString().Should().Contain(expected).And.NotContain(Calls.ClientKey);
        world.Store.Values.Should().NotContainKey("chat:10");
        world.Logs.Lines.Should().NotContain(line => line.Contains(Calls.ClientKey, StringComparison.Ordinal));
    }
}
