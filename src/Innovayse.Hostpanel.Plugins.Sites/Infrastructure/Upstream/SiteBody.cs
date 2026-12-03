using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// A site as the site service writes it: the member that names the release live on the preview still carries the service's
/// older name for the preview environment. The plugin's own <see cref="SiteInfo"/> never sees that name.
/// </summary>
/// <param name="Id">The site's id in the site service.</param>
/// <param name="Slug">The URL-safe name, unique in the site service.</param>
/// <param name="DisplayName">The name the owner gave it.</param>
/// <param name="OwnerRef">The normalised owner reference.</param>
/// <param name="Status">The lifecycle status name.</param>
/// <param name="Prod">The hosting account, or null until one is set.</param>
/// <param name="LastVersionNumber">The number of the latest version; 0 before the first.</param>
/// <param name="LiveStageRelease">The release live on the preview, or null.</param>
/// <param name="LiveProdRelease">The release live on prod, or null.</param>
/// <param name="PreviewFrameOrigin">The one origin allowed to frame the private preview, or null.</param>
internal sealed record SiteBody(
    Guid Id,
    string Slug,
    string DisplayName,
    string OwnerRef,
    string Status,
    TargetInfo? Prod,
    int LastVersionNumber,
    string? LiveStageRelease,
    string? LiveProdRelease,
    string? PreviewFrameOrigin = null)
{
    /// <summary>The site in the plugin's own vocabulary.</summary>
    /// <returns>The site.</returns>
    public SiteInfo ToInfo() => new(Id, Slug, DisplayName, OwnerRef, Status, Prod, LastVersionNumber, LiveStageRelease, LiveProdRelease, PreviewFrameOrigin);
}
