namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>One message of a conversation as the AI service keeps it.</summary>
/// <param name="Id">The message.</param>
/// <param name="Role"><c>user</c> or <c>assistant</c>.</param>
/// <param name="Content">The text.</param>
/// <param name="Partial">Whether the answer was cut off before it was complete.</param>
/// <param name="CreatedAt">When it was written.</param>
internal sealed record ConversationMessageInfo(Guid Id, string Role, string? Content, bool Partial, DateTimeOffset CreatedAt);
