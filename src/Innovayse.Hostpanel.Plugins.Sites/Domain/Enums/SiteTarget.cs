namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>
/// The environments of a site; the path segment of <c>PUT .../targets/{environment}</c>. Never persisted and never
/// sent as a number: <c>SiteTargetExtensions.ToPathSegment</c> is its only wire form.
/// </summary>
internal enum SiteTarget
{
    /// <summary>Where every version is previewed.</summary>
    Stage = 1,

    /// <summary>The live site.</summary>
    Prod = 2,
}
