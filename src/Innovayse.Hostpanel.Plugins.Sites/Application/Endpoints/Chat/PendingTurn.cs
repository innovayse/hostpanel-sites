namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;

/// <summary>
/// A turn the AI took whose answer the kept chat does not hold yet: the stream that started it may have been cut off,
/// while the AI service runs it to its end.
/// </summary>
/// <param name="LastVersionNumber">The site's latest version when the turn started, to tell whether it made a new one.</param>
internal sealed record PendingTurn(int LastVersionNumber);
