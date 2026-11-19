using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

/// <summary>Converts a <see cref="SiteEnvironment"/> to the path segment innovayse-sites names it by.</summary>
internal static class SiteEnvironmentExtensions
{
    /// <summary>The path segment of the preview environment.</summary>
    private const string StageSegment = "stage";

    /// <summary>The path segment of the live environment.</summary>
    private const string ProdSegment = "prod";

    /// <summary>The path segment of an environment, e.g. <c>stage</c>.</summary>
    /// <param name="environment">Stage (the preview) or prod (the live site).</param>
    /// <returns>The lower-case segment innovayse-sites routes on.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined environment.</exception>
    public static string ToPathSegment(this SiteEnvironment environment) => environment switch
    {
        SiteEnvironment.Stage => StageSegment,
        SiteEnvironment.Prod => ProdSegment,

        // An undefined value would otherwise reach the wire as a number and address another route.
        _ => throw new ArgumentOutOfRangeException(nameof(environment), environment, "Not a site environment."),
    };
}
