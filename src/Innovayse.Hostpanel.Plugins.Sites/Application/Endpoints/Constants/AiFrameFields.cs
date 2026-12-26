namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The members of the AI service's chat turn events the plugin reads.</summary>
internal static class AiFrameFields
{
    /// <summary>The id of a started conversation, a GUID string.</summary>
    public const string ConversationId = "conversationId";

    /// <summary>A piece of answer text.</summary>
    public const string Text = "text";

    /// <summary>The name of the tool a call names.</summary>
    public const string Tool = "tool";

    /// <summary>An error code, on an error event or a failed tool result.</summary>
    public const string Code = "code";

    /// <summary>Whether a tool's step worked, a JSON boolean.</summary>
    public const string Ok = "ok";

    /// <summary>Why a finished turn ended, on the done event; see <see cref="AiStopReasons"/>.</summary>
    public const string StopReason = "stopReason";

    /// <summary>The owner's credits left after the turn, a JSON number.</summary>
    public const string RemainingCredits = "remainingCredits";

    /// <summary>The credits the turn charged, a JSON number.</summary>
    public const string ChargedCredits = "chargedCredits";
}
