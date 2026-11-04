namespace Innovayse.HostpanelPlugins.Sites.Endpoints;

/// <summary>One chat message kept for the history route.</summary>
/// <param name="Role"><c>user</c> or <c>assistant</c>.</param>
/// <param name="Text">The text.</param>
internal sealed record ChatEntry(string Role, string Text);
