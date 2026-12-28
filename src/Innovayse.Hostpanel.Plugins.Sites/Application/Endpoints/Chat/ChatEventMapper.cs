using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Ui;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;

/// <summary>
/// Turns the AI service's turn events into the host chat block's vocabulary (<c>delta</c>, <c>status</c>, <c>step</c>; the routes add
/// the result card and write a failure sentence), in the caller's language. The AI's <c>done</c> and <c>error</c> are never
/// forwarded under those names: the host reserves them (<see cref="HostStreamEventNames"/>). Thinking is not shown; a tool is named only from a fixed vocabulary; a tool's
/// summary, paths and upstream messages never reach the client.
/// </summary>
internal static class ChatEventMapper
{
    /// <summary>The key of the step that checks a version.</summary>
    public const string StepChecking = "checking";

    /// <summary>The key of the step that puts a version on the preview.</summary>
    public const string StepDeploying = "deploying";

    /// <summary>The step of a tool the client has no friendly name for.</summary>
    private const string StepWorking = "working";

    /// <summary>The key of the step that looks through the site's files and blocks.</summary>
    private const string StepSearching = "searching";

    /// <summary>The key of the step that adds a picture.</summary>
    private const string StepPicture = "picture";

    /// <summary>The key of the step that reads the site.</summary>
    private const string StepReading = "reading";

    /// <summary>The key of the step that edits the site.</summary>
    private const string StepWriting = "writing";

    /// <summary>The key of the step that saves a version.</summary>
    private const string StepSaving = "saving";

    /// <summary>The step each tool belongs to; several tools share one row, so the list stays short.</summary>
    private static readonly Dictionary<string, string> ToolSteps = new(StringComparer.Ordinal)
    {
        [AiToolNames.GetSiteDefinition] = StepReading,
        [AiToolNames.ReadFile] = StepReading,
        [AiToolNames.ListFiles] = StepSearching,
        [AiToolNames.ListBlocks] = StepSearching,
        [AiToolNames.GetCodePolicy] = StepReading,
        [AiToolNames.GetStatus] = StepReading,
        [AiToolNames.WriteFile] = StepWriting,
        [AiToolNames.SetSiteField] = StepWriting,
        [AiToolNames.DeleteFile] = StepWriting,
        [AiToolNames.ImportImage] = StepPicture,
        [AiToolNames.CommitVersion] = StepSaving,
        [AiToolNames.CheckVersion] = StepChecking,
        [AiToolNames.DeployPreview] = StepDeploying,
    };

    /// <summary>A step's sentences: while it runs, and once it finished.</summary>
    private static readonly Dictionary<string, (string Running, string Done)> StepTexts = new(StringComparer.Ordinal)
    {
        [StepSearching] = (TextKeys.ToolSearching, TextKeys.ToolSearchingDone),
        [StepPicture] = (TextKeys.ToolPicture, TextKeys.ToolPictureDone),
        [StepReading] = (TextKeys.ToolReading, TextKeys.ToolReadingDone),
        [StepWriting] = (TextKeys.ToolWriting, TextKeys.ToolWritingDone),
        [StepSaving] = (TextKeys.ToolSaving, TextKeys.ToolSavingDone),
        [StepChecking] = (TextKeys.ToolChecking, TextKeys.ToolCheckingDone),
        [StepDeploying] = (TextKeys.ToolDeploying, TextKeys.ToolDeployingDone),
        [StepWorking] = (TextKeys.ToolWorking, TextKeys.ToolWorkingDone),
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
            case AiFrameNames.ToolCall or AiFrameNames.ToolResult when Str(data, AiFrameFields.Tool) == AiToolNames.ReportUnbuilt && Str(data, AiFrameFields.Code) != AiErrorCodes.AiToolLoop:
                // The AI's note to itself touches nothing on the site, so it is no step of the work.
                return new ChatStep(null, null, false, null, false);
            case AiFrameNames.ToolCall:
                var running = StepOf(Str(data, AiFrameFields.Tool));
                return Step(running, Texts.Get(StepTexts[running].Running, language), PluginChatEvents.StepRunning);
            case AiFrameNames.ToolResult:
                if (Str(data, AiFrameFields.Code) == AiErrorCodes.AiToolLoop)
                {
                    return new ChatStep(Event(ChatEventNames.Status, Texts.Get(TextKeys.ChatNewConversationNext, language)), null, true, null, false);
                }

                // The tool's "ok" only says the tool ran: whether its version really passed is read from the version when the turn ends.
                var finished = StepOf(Str(data, AiFrameFields.Tool));
                return IsSuccessfulResult(frame)
                    ? Step(finished, Texts.Get(StepTexts[finished].Done, language), PluginChatEvents.StepDone)
                    : Step(finished, Texts.Get(TextKeys.ToolFailed, language), PluginChatEvents.StepFailed);
            case AiFrameNames.Usage:
                return data.ValueKind == JsonValueKind.Object && data.TryGetProperty(AiFrameFields.RemainingCredits, out var left) && left.ValueKind == JsonValueKind.Number && left.TryGetDecimal(out var credits)
                    ? Status(Texts.Get(TextKeys.ChatCreditsLeft, language, Math.Floor(Math.Max(0m, credits)).ToString(CultureInfo.InvariantCulture)))
                    : new ChatStep(null, null, false, null, false);
            case AiFrameNames.Error:
                // The turn is over once the AI reports a failure; the routes write the sentence into the reply.
                var code = Str(data, AiFrameFields.Code);
                return new ChatStep(null, null, false, null, true, ErrorText(code, language), code);
            case AiFrameNames.Done:
                // The end of the stream is the end of the turn for the chat block, so the AI's done shows nothing, unless the
                // turn stopped part way for lack of credits: the AI reports that as an ordinary end, not as an error.
                return Str(data, AiFrameFields.StopReason) == AiStopReasons.CreditsExhausted
                    ? new ChatStep(null, null, false, null, true, Texts.Get(TextKeys.ChatCreditsShort, language), AiErrorCodes.BudgetExceeded)
                    : new ChatStep(null, null, false, null, true);
            default:
                return new ChatStep(null, null, false, null, false);
        }
    }

    /// <summary>Whether an AI event is a tool's result that worked.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>True for a <c>tool.result</c> with <c>ok: true</c>.</returns>
    public static bool IsSuccessfulResult(SseFrame frame)
    {
        return frame.Event == AiFrameNames.ToolResult && frame.Data.ValueKind == JsonValueKind.Object
            && frame.Data.TryGetProperty(AiFrameFields.Ok, out var flag) && flag.ValueKind == JsonValueKind.True;
    }

    /// <summary>The credits a usage event says the turn charged.</summary>
    /// <param name="frame">The AI event.</param>
    /// <returns>The credits, or null for any other event or an odd value.</returns>
    public static decimal? ChargedOf(SseFrame frame) =>
        frame.Event == AiFrameNames.Usage && frame.Data.ValueKind == JsonValueKind.Object
        && frame.Data.TryGetProperty(AiFrameFields.ChargedCredits, out var charged) && charged.ValueKind == JsonValueKind.Number && charged.TryGetDecimal(out var credits)
            ? credits
            : null;

    /// <summary>The sentence of an AI error code, in a language.</summary>
    /// <param name="code">The code, or null.</param>
    /// <param name="language">The language.</param>
    /// <returns>The sentence.</returns>
    public static string ErrorText(string? code, string language) => code switch
    {
        AiErrorCodes.BudgetExceeded => Texts.Get(TextKeys.ChatNoCredits, language),
        AiErrorCodes.AiKeyMissing => Texts.Get(TextKeys.AiKeyMissing, language),
        AiErrorCodes.AiKeyInvalid or AiErrorCodes.Http401 => Texts.Get(TextKeys.AiKeyInvalid, language),
        AiErrorCodes.AiKeyRevoked => Texts.Get(TextKeys.AiKeyRevoked, language),
        AiErrorCodes.AiKeyExpired => Texts.Get(TextKeys.AiKeyExpired, language),
        AiErrorCodes.AiKeyOwnerForbidden or AiErrorCodes.Http403 => Texts.Get(TextKeys.AiKeyOwnerForbidden, language),
        AiErrorCodes.SitesOwnerPaused => Texts.Get(TextKeys.ChatPaused, language),
        UpstreamCodes.LaunchAccessForbidden => Texts.Get(TextKeys.SiteLaunchForbidden, language),
        AiErrorCodes.AiRateLimited or AiErrorCodes.QuotaExceeded or AiErrorCodes.Http429 => Texts.Get(TextKeys.ChatRateLimited, language),
        AiErrorCodes.ConcurrencyLimited => Texts.Get(TextKeys.ChatOneAtATime, language),
        AiErrorCodes.AiUnavailable => Texts.Get(TextKeys.ChatUnavailable, language),
        AiErrorCodes.AiTimeout => Texts.Get(TextKeys.ChatTimeout, language),
        _ when IsAdminSide(code) => Texts.Get(TextKeys.ChatAdminIssue, language),
        AiErrorCodes.AiToolLoop => Texts.Get(TextKeys.ChatNewConversationNext, language),
        _ => Texts.Get(TextKeys.ChatFailed, language),
    };

    /// <summary>
    /// Whether a code means our own setup is wrong (a provider credential or model id, a tier with no route): the client
    /// cannot fix it by retrying, so <c>ChatRoutes</c> logs a refused turn start with one of these codes as an error, and
    /// any other code as information. The client's own key and credit codes are not among them.
    /// </summary>
    /// <param name="code">The code, or null.</param>
    /// <returns>True for a configuration problem.</returns>
    public static bool IsAdminSide(string? code) => code is AiErrorCodes.AiProviderMisconfigured or AiErrorCodes.AiTierNotRoutable
        or AiErrorCodes.AiTierNotFound or AiErrorCodes.AiProductNotFound;

    /// <summary>A chat block event carrying a text.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="text">The text.</param>
    /// <returns>The event.</returns>
    public static PluginEvent Event(string type, string text) => PluginEvent.FromJson(new ChatTextView(text), type);

    /// <summary>The row of a tool.</summary>
    /// <param name="tool">The tool's name, or null.</param>
    /// <returns>The step's key.</returns>
    private static string StepOf(string? tool) => ToolSteps.GetValueOrDefault(tool ?? string.Empty, StepWorking);

    /// <summary>A step row.</summary>
    /// <param name="id">The row's key.</param>
    /// <param name="label">The sentence.</param>
    /// <param name="state">The state.</param>
    /// <returns>The step.</returns>
    private static ChatStep Step(string id, string label, string state) =>
        new(PluginEvent.FromJson(new ChatStepView(id, label, state), PluginChatEvents.Step), null, false, null, false);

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
