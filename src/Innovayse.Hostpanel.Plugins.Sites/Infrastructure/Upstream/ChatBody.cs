namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST internal/sites/chat</c>.</summary>
/// <param name="OwnerRef">The owner reference, already normalised.</param>
/// <param name="SiteId">The site the turn works on.</param>
/// <param name="ConversationId">The conversation to continue, or null for a new one.</param>
/// <param name="Message">The user's message.</param>
/// <param name="Locale">The user's language, or null.</param>
internal sealed record ChatBody(string OwnerRef, Guid SiteId, Guid? ConversationId, string Message, string? Locale);
