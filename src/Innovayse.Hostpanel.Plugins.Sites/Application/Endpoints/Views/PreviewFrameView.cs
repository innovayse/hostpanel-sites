namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The address the builder's preview block frames.</summary>
/// <param name="Url">A single-use link to the private preview, or null when it cannot be opened now.</param>
internal sealed record PreviewFrameView(string? Url);
