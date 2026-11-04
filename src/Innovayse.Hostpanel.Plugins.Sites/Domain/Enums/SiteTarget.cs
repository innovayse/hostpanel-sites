namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>The environments of a site; the path segment of <c>PUT .../targets/{environment}</c>.</summary>
internal enum SiteTarget
{
    /// <summary>Where every version is previewed.</summary>
    Stage,

    /// <summary>The live site.</summary>
    Prod,
}
