namespace Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

/// <summary>A chat turn to start.</summary>
/// <param name="OwnerRef">The owner.</param>
/// <param name="SiteId">The site.</param>
/// <param name="ConversationId">The conversation to continue, or null for a new one.</param>
/// <param name="Message">The user's message.</param>
/// <param name="Locale">The user's language, or null.</param>
internal sealed record ChatInstruction(string OwnerRef, Guid SiteId, Guid? ConversationId, string Message, string? Locale);
