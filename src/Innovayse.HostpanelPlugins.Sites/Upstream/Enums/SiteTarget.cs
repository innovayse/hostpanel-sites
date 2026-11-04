namespace Innovayse.HostpanelPlugins.Sites.Upstream.Enums;

/// <summary>
/// The environments of a site; the path segment of <c>PUT .../targets/{environment}</c>. Never persisted and never
/// sent as a number: <see cref="Extensions.SiteTargetExtensions.ToPathSegment"/> is its only wire form.
/// </summary>
internal enum SiteTarget
{
    /// <summary>Where every version is previewed.</summary>
    Stage = 1,

    /// <summary>The live site.</summary>
    Prod = 2,
}
