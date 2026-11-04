using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>What one AI event means for the chat block: the event to show, and what to remember.</summary>
/// <param name="Event">The chat block event, or null to show nothing.</param>
/// <param name="ConversationId">A conversation the AI started, to keep; or null.</param>
/// <param name="ForgetConversation">Whether the next message starts a new conversation.</param>
/// <param name="Text">Assistant text to add to the reply being written, or null.</param>
/// <param name="IsDone">Whether the turn ended.</param>
internal sealed record ChatStep(PluginEvent? Event, Guid? ConversationId, bool ForgetConversation, string? Text, bool IsDone);
