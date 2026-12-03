namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A site as the site service shows it.</summary>
/// <param name="Id">The site's id in the site service.</param>
/// <param name="Slug">The URL-safe name, unique in the site service.</param>
/// <param name="DisplayName">The name the owner gave it.</param>
/// <param name="OwnerRef">The normalised owner reference (<c>prefix:clientRef</c>).</param>
/// <param name="Status">The lifecycle status name, as the site service writes it.</param>
/// <param name="Prod">The hosting account, or null until one is set.</param>
/// <param name="LastVersionNumber">The number of the latest version; 0 before the first.</param>
/// <param name="LivePreviewRelease">The release live on the preview, or null.</param>
/// <param name="LiveProdRelease">The release live on prod, or null.</param>
/// <param name="PreviewFrameOrigin">The one origin the site service lets frame the private preview, or null for none.</param>
internal sealed record SiteInfo(
    Guid Id,
    string Slug,
    string DisplayName,
    string OwnerRef,
    string Status,
    TargetInfo? Prod,
    int LastVersionNumber,
    string? LivePreviewRelease,
    string? LiveProdRelease,
    string? PreviewFrameOrigin = null);
