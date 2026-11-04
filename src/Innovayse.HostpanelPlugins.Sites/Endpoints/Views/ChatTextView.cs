namespace Innovayse.HostpanelPlugins.Sites.Endpoints.Views;

/// <summary>The payload of a chat block event that carries a sentence or answer text.</summary>
/// <param name="Text">The text.</param>
internal sealed record ChatTextView(string Text);
