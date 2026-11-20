using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

/// <summary>Converts a <see cref="SiteEnvironment"/> to the path segment the site service names it by.</summary>
internal static class SiteEnvironmentExtensions
{
    /// <summary>The path segment of the preview environment; the site service still routes it as <c>stage</c>.</summary>
    private const string PreviewSegment = "stage";

    /// <summary>The path segment of the live environment.</summary>
    private const string ProdSegment = "prod";

    /// <summary>The path segment of an environment, e.g. <c>stage</c>.</summary>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <returns>The lower-case segment the site service routes on.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined environment.</exception>
    public static string ToPathSegment(this SiteEnvironment environment) => environment switch
    {
        SiteEnvironment.Preview => PreviewSegment,
        SiteEnvironment.Prod => ProdSegment,

        // An undefined value would otherwise reach the wire as a number and address another route.
        _ => throw new ArgumentOutOfRangeException(nameof(environment), environment, "Not a site environment."),
    };
}
