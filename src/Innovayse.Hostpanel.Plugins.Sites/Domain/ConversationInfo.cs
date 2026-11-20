namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A conversation of a site as the AI service answers it: whether a turn still runs and its user and assistant messages.</summary>
/// <param name="Id">The conversation.</param>
/// <param name="Running">Whether a turn of it still runs on the AI's side.</param>
/// <param name="TurnStartedAt">When the running turn started; null when none runs.</param>
/// <param name="Messages">The user and assistant messages, oldest first.</param>
internal sealed record ConversationInfo(Guid Id, bool Running, DateTimeOffset? TurnStartedAt, IReadOnlyList<ConversationMessageInfo> Messages);
