namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A site as innovayse-sites shows it.</summary>
/// <param name="Id">The site's id in innovayse-sites.</param>
/// <param name="Slug">The URL-safe name, unique per innovayse-sites.</param>
/// <param name="DisplayName">The name the owner gave it.</param>
/// <param name="OwnerRef">The normalised owner reference (<c>prefix:clientRef</c>).</param>
/// <param name="Status">The lifecycle status name, as innovayse-sites writes it.</param>
/// <param name="Stage">The stage target, or null until one is set.</param>
/// <param name="Prod">The prod target, or null until one is set.</param>
/// <param name="LastVersionNumber">The number of the latest version; 0 before the first.</param>
/// <param name="LiveStageRelease">The release live on stage, or null.</param>
/// <param name="LiveProdRelease">The release live on prod, or null.</param>
internal sealed record SiteInfo(
    Guid Id,
    string Slug,
    string DisplayName,
    string OwnerRef,
    string Status,
    TargetInfo? Stage,
    TargetInfo? Prod,
    int LastVersionNumber,
    string? LiveStageRelease,
    string? LiveProdRelease);
