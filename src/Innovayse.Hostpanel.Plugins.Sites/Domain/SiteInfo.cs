namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A site as innovayse-sites shows it.</summary>
/// <param name="Id">Site id.</param>
/// <param name="Slug">Slug.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="OwnerRef">Owner.</param>
/// <param name="Status">Lifecycle status.</param>
/// <param name="Stage">Stage target, once set.</param>
/// <param name="Prod">Prod target, once set.</param>
/// <param name="LastVersionNumber">Latest version number.</param>
/// <param name="LiveStageRelease">Release live on stage, or null.</param>
/// <param name="LiveProdRelease">Release live on prod, or null.</param>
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
