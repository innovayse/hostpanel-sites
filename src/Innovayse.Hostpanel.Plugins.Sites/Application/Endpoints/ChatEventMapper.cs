using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// Turns innovayse-ai's turn events into the host chat block's vocabulary (<c>delta</c>, <c>status</c>; the routes add
/// <c>link</c> and write a failure sentence), in the caller's language. The AI's <c>done</c> and <c>error</c> are never
/// forwarded under those names: the host reserves them (<see cref="HostStreamEventNames"/>). Thinking is not shown; a tool is named only from a fixed vocabulary; a tool's
/// summary, paths and upstream messages never reach the client.
/// </summary>
internal static class ChatEventMapper
{
    /// <summary>The tools the client sees by a friendly name; any other is "working on your site".</summary>
    private static readonly Dictionary<string, string> ToolTexts = new(StringComparer.Ordinal)
    {
        [AiToolNames.GetSiteDefinition] = TextKeys.ToolReading,
        [AiToolNames.ReadFile] = TextKeys.ToolReading,
        [AiToolNames.ListFiles] = TextKeys.ToolReading,
        [AiToolNames.ListBlocks] = TextKeys.ToolReading,
        [AiToolNames.GetStatus] = TextKeys.ToolReading,
        [AiToolNames.WriteFile] = TextKeys.ToolWriting,
        [AiToolNames.DeleteFile] = TextKeys.ToolWriting,
        [AiToolNames.CommitVersion] = TextKeys.ToolSaving,
        [AiToolNames.CheckVersion] = TextKeys.ToolChecking,
        [AiToolNames.DeployStage] = TextKeys.ToolDeploying,
    };

    /// <summary>Maps one event.</summary>
    /// <param name="frame">The AI event.</param>
    /// <param name="language">The caller's language.</param>
    /// <returns>What it means.</returns>
    public static ChatStep Map(SseFrame frame, string language)
    {
        var data = frame.Data;
        switch (frame.Event)
        {
            case AiFrameNames.ConversationStarted:
                return new ChatStep(null, Guid.TryParse(Str(data, AiFrameFields.ConversationId), out var id) ? id : null, false, null, false);
            case AiFrameNames.MessageDelta:
                var text = Str(data, AiFrameFields.Text) ?? string.Empty;
                return new ChatStep(Event(ChatEventNames.Delta, text), null, false, text, false);
            case AiFrameNames.ToolCall:
                var tool = ToolTexts.GetValueOrDefault(Str(data, AiFrameFields.Tool) ?? string.Empty, TextKeys.ToolWorking);
                return Status(Texts.Get(tool, language));
            case AiFrameNames.ToolResult:
                if (Str(data, AiFrameFields.Code) == AiErrorCodes.AiToolLoop)
                {
                    return new ChatStep(Event(ChatEventNames.Status, Texts.Get(TextKeys.ChatNewConversationNext, language)), null, true, null, false);
                }

                // A step that worked shows nothing: the step on screen stays until the next one starts.
                return IsSuccessfulResult(frame) ? new ChatStep(null, null, false, null, false) : Status(Texts.Get(TextKeys.ToolFailed, language));
            case AiFrameNames.Usage:
                return data.ValueKind == JsonValueKind.Object && data.TryGetProperty(AiFrameFields.RemainingCredits, out var left) && left.ValueKind == JsonValueKind.Number && left.TryGetDecimal(out var credits)
                    ? Status(Texts.Get(TextKeys.ChatCreditsLeft, language, Math.Floor(Math.Max(0m, credits)).ToString(CultureInfo.InvariantCulture)))
                    : new ChatStep(null, null, false, null, false);
            case AiFrameNames.Error:
                // The turn is over once the AI reports a failure; the routes write the sentence into the reply.
                return new ChatStep(null, null, false, null, true, ErrorText(Str(data, AiFrameFields.Code), language));
            case AiFrameNames.Done:
                // The end of the stream is the end of the turn for the chat block, so the AI's done shows nothing.
                return new ChatStep(null, null, false, null, true);
            default:
                return new ChatStep(null, null, false, null, false);
        }
    }

    /// <summary>The tool an AI event calls.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>The tool's name for a <c>tool.call</c>; otherwise null.</returns>
    public static string? ToolOf(SseFrame frame)
    {
        return frame.Event == AiFrameNames.ToolCall ? Str(frame.Data, AiFrameFields.Tool) : null;
    }

    /// <summary>Whether an AI event is a tool's result that worked.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>True for a <c>tool.result</c> with <c>ok: true</c>.</returns>
    public static bool IsSuccessfulResult(SseFrame frame)
    {
        return frame.Event == AiFrameNames.ToolResult && frame.Data.ValueKind == JsonValueKind.Object
            && frame.Data.TryGetProperty(AiFrameFields.Ok, out var flag) && flag.ValueKind == JsonValueKind.True;
    }

    /// <summary>The sentence of an AI error code, in a language.</summary>
    /// <param name="code">The code, or null.</param>
    /// <param name="language">The language.</param>
    /// <returns>The sentence.</returns>
    public static string ErrorText(string? code, string language) => code switch
    {
        AiErrorCodes.BudgetExceeded => Texts.Get(TextKeys.ChatNoCredits, language),
        AiErrorCodes.SitesOwnerPaused => Texts.Get(TextKeys.ChatPaused, language),
        AiErrorCodes.AiRateLimited or AiErrorCodes.QuotaExceeded => Texts.Get(TextKeys.ChatRateLimited, language),
        AiErrorCodes.ConcurrencyLimited => Texts.Get(TextKeys.ChatOneAtATime, language),
        AiErrorCodes.AiUnavailable => Texts.Get(TextKeys.ChatUnavailable, language),
        AiErrorCodes.AiTimeout => Texts.Get(TextKeys.ChatTimeout, language),
        _ when IsAdminSide(code) => Texts.Get(TextKeys.ChatAdminIssue, language),
        AiErrorCodes.AiToolLoop => Texts.Get(TextKeys.ChatNewConversationNext, language),
        _ => Texts.Get(TextKeys.ChatFailed, language),
    };

    /// <summary>
    /// Whether a code means our own setup is wrong (a provider credential or model id, a tier with no route, a plugin
    /// key the AI refuses): the client cannot fix it by retrying, so they read that we know and are fixing it.
    /// </summary>
    /// <param name="code">The code, or null.</param>
    /// <returns>True for a configuration problem.</returns>
    public static bool IsAdminSide(string? code) => code is AiErrorCodes.AiProviderMisconfigured or AiErrorCodes.AiTierNotRoutable or AiErrorCodes.AiTierNotFound
        or AiErrorCodes.AiProductNotFound or AiErrorCodes.Http401 or AiErrorCodes.Http403;

    /// <summary>A chat block event carrying a text.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="text">The text.</param>
    /// <returns>The event.</returns>
    public static PluginEvent Event(string type, string text) => PluginEvent.FromJson(new ChatTextView(text), type);

    /// <summary>A status step.</summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The step.</returns>
    private static ChatStep Status(string text) => new(Event(ChatEventNames.Status, text), null, false, null, false);

    /// <summary>A string property of an object, or null.</summary>
    /// <param name="data">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value, or null.</returns>
    private static string? Str(JsonElement data, string name) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
