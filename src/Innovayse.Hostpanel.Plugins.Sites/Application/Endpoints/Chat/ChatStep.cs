using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;

/// <summary>What one AI event means for the chat block: the event to show, and what to remember.</summary>
/// <param name="Event">The chat block event, or null to show nothing.</param>
/// <param name="ConversationId">A conversation the AI started, to keep; or null.</param>
/// <param name="ForgetConversation">Whether the next message starts a new conversation.</param>
/// <param name="Text">Assistant text to add to the reply being written, or null.</param>
/// <param name="IsDone">Whether the turn ended.</param>
/// <param name="Failure">
/// The sentence of a turn the AI failed or stopped for lack of credits, in the caller's language, or null; the routes write it into the reply, because
/// how it is shown depends on what the reply already holds.
/// </param>
/// <param name="FailureCode">The AI's code of that failure, or null.</param>
internal sealed record ChatStep(
    PluginEvent? Event,
    Guid? ConversationId,
    bool ForgetConversation,
    string? Text,
    bool IsDone,
    string? Failure = null,
    string? FailureCode = null);
