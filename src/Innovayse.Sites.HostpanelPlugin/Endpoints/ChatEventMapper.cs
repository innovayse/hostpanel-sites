using System.Globalization;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Upstream;

namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>What one AI event means for the chat block: the event to show, and what to remember.</summary>
/// <param name="Event">The chat block event, or null to show nothing.</param>
/// <param name="ConversationId">A conversation the AI started, to keep; or null.</param>
/// <param name="ForgetConversation">Whether the next message starts a new conversation.</param>
/// <param name="Text">Assistant text to add to the reply being written, or null.</param>
/// <param name="IsDone">Whether the turn ended.</param>
internal sealed record ChatStep(PluginEvent? Event, Guid? ConversationId, bool ForgetConversation, string? Text, bool IsDone);

/// <summary>
/// Turns innovayse-ai's turn events into the host chat block's vocabulary (<c>delta</c>, <c>status</c>, <c>error</c>,
/// <c>done</c>; the routes add <c>link</c>), in the caller's language. Thinking is not shown; a tool is named only from a fixed vocabulary; a tool's
/// summary, paths and upstream messages never reach the client.
/// </summary>
internal static class ChatEventMapper
{
    /// <summary>The tools the client sees by a friendly name; any other is "working on your site".</summary>
    private static readonly Dictionary<string, string> ToolTexts = new(StringComparer.Ordinal)
    {
        ["get_site_definition"] = "tool.reading",
        ["read_file"] = "tool.reading",
        ["list_files"] = "tool.reading",
        ["list_blocks"] = "tool.reading",
        ["get_status"] = "tool.reading",
        ["write_file"] = "tool.writing",
        ["delete_file"] = "tool.writing",
        ["commit_version"] = "tool.saving",
        ["check_version"] = "tool.checking",
        ["deploy_stage"] = "tool.deploying",
    };

    /// <summary>Maps one event.</summary>
    /// <param name="frame">The AI event.</param>
    /// <param name="language">The caller's language.</param>
    /// <returns>What it means.</returns>
    public static ChatStep Map(SseFrame frame, string language)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var data = frame.Data;
        switch (frame.Event)
        {
            case "conversation.started":
                return new ChatStep(null, Guid.TryParse(Str(data, "conversationId"), out var id) ? id : null, false, null, false);
            case "message.delta":
                var text = Str(data, "text") ?? string.Empty;
                return new ChatStep(Event("delta", text), null, false, text, false);
            case "tool.call":
                var tool = ToolTexts.GetValueOrDefault(Str(data, "tool") ?? string.Empty, "tool.working");
                return Status(Texts.Get(tool, language));
            case "tool.result":
                if (Str(data, "code") == "AI_TOOL_LOOP")
                {
                    return new ChatStep(Event("status", Texts.Get("chat.newConversationNext", language)), null, true, null, false);
                }

                // A step that worked shows nothing: the step on screen stays until the next one starts.
                return IsSuccessfulResult(frame) ? new ChatStep(null, null, false, null, false) : Status(Texts.Get("tool.failed", language));
            case "usage":
                return data.ValueKind == JsonValueKind.Object && data.TryGetProperty("remainingCredits", out var left) && left.ValueKind == JsonValueKind.Number && left.TryGetDecimal(out var credits)
                    ? Status(Texts.Get("chat.creditsLeft", language, Math.Floor(Math.Max(0m, credits)).ToString(CultureInfo.InvariantCulture)))
                    : new ChatStep(null, null, false, null, false);
            case "error":
                return new ChatStep(Event("error", ErrorText(Str(data, "code"), language)), null, false, null, false);
            case "done":
                return new ChatStep(new PluginEvent("done", JsonSerializer.SerializeToElement(new { })), null, false, null, true);
            default:
                return new ChatStep(null, null, false, null, false);
        }
    }

    /// <summary>The tool an AI event calls.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>The tool's name for a <c>tool.call</c>; otherwise null.</returns>
    public static string? ToolOf(SseFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return frame.Event == "tool.call" ? Str(frame.Data, "tool") : null;
    }

    /// <summary>Whether an AI event is a tool's result that worked.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>True for a <c>tool.result</c> with <c>ok: true</c>.</returns>
    public static bool IsSuccessfulResult(SseFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return frame.Event == "tool.result" && frame.Data.ValueKind == JsonValueKind.Object
            && frame.Data.TryGetProperty("ok", out var flag) && flag.ValueKind == JsonValueKind.True;
    }

    /// <summary>The sentence of an AI error code, in a language.</summary>
    /// <param name="code">The code, or null.</param>
    /// <param name="language">The language.</param>
    /// <returns>The sentence.</returns>
    public static string ErrorText(string? code, string language) => code switch
    {
        "BUDGET_EXCEEDED" => Texts.Get("chat.noCredits", language),
        "SITES_OWNER_PAUSED" => Texts.Get("chat.paused", language),
        "AI_RATE_LIMITED" or "QUOTA_EXCEEDED" => Texts.Get("chat.rateLimited", language),
        "CONCURRENCY_LIMITED" => Texts.Get("chat.oneAtATime", language),
        "AI_UNAVAILABLE" => Texts.Get("chat.unavailable", language),
        "AI_TIMEOUT" => Texts.Get("chat.timeout", language),
        _ when IsAdminSide(code) => Texts.Get("chat.adminIssue", language),
        "AI_TOOL_LOOP" => Texts.Get("chat.newConversationNext", language),
        _ => Texts.Get("chat.failed", language),
    };

    /// <summary>
    /// Whether a code means our own setup is wrong (a provider credential or model id, a tier with no route, a plugin
    /// key the AI refuses): the client cannot fix it by retrying, so they read that we know and are fixing it.
    /// </summary>
    /// <param name="code">The code, or null.</param>
    /// <returns>True for a configuration problem.</returns>
    public static bool IsAdminSide(string? code) => code is "AI_PROVIDER_MISCONFIGURED" or "AI_TIER_NOT_ROUTABLE" or "AI_TIER_NOT_FOUND"
        or "AI_PRODUCT_NOT_FOUND" or "HTTP_401" or "HTTP_403";

    /// <summary>A chat block event carrying a text.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="text">The text.</param>
    /// <returns>The event.</returns>
    public static PluginEvent Event(string type, string text) => new(type, JsonSerializer.SerializeToElement(new { text }));

    /// <summary>A status step.</summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The step.</returns>
    private static ChatStep Status(string text) => new(Event("status", text), null, false, null, false);

    /// <summary>A string property of an object, or null.</summary>
    /// <param name="data">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value, or null.</returns>
    private static string? Str(JsonElement data, string name) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
