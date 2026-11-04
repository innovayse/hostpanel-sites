namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A chat turn to start.</summary>
/// <param name="OwnerRef">The owner reference, normalised before it is sent.</param>
/// <param name="SiteId">The site the turn works on.</param>
/// <param name="ConversationId">The conversation to continue, or null for a new one.</param>
/// <param name="Message">The user's message.</param>
/// <param name="Locale">The user's language (<c>en</c>, <c>ru</c>, <c>hy</c>), or null.</param>
internal sealed record ChatRequest(string OwnerRef, Guid SiteId, Guid? ConversationId, string Message, string? Locale);
