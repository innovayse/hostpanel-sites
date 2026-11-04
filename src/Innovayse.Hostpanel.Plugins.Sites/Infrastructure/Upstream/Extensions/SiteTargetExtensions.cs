using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

/// <summary>Converts a <see cref="SiteTarget"/> to the path segment innovayse-sites names it by.</summary>
internal static class SiteTargetExtensions
{
    /// <summary>The path segment of the stage target.</summary>
    private const string StageSegment = "stage";

    /// <summary>The path segment of the prod target.</summary>
    private const string ProdSegment = "prod";

    /// <summary>The path segment of a target, e.g. <c>stage</c>.</summary>
    /// <param name="target">Stage or prod.</param>
    /// <returns>The lower-case segment innovayse-sites routes on.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined target.</exception>
    public static string ToPathSegment(this SiteTarget target) => target switch
    {
        SiteTarget.Stage => StageSegment,
        SiteTarget.Prod => ProdSegment,

        // An undefined value would otherwise reach the wire as a number and address another route.
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Not a site target."),
    };
}
