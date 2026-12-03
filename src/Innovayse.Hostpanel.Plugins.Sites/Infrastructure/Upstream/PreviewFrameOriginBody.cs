namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>PUT sites/{id}/preview-frame-origin</c>.</summary>
/// <param name="Origin">The one origin allowed to frame the private preview, <c>https://host[:port]</c>.</param>
internal sealed record PreviewFrameOriginBody(string Origin);
