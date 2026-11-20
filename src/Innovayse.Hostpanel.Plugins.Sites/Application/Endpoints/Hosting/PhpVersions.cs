using System.Globalization;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>Chooses the PHP version a site's websites run with from the ones the hosting account offers.</summary>
internal static partial class PhpVersions
{
    /// <summary>The oldest PHP the generated sites run on, as a client reads it.</summary>
    public const string MinimumText = "8.3";

    /// <summary>The oldest PHP the generated sites run on.</summary>
    private static readonly Version Minimum = new(8, 3);

    /// <summary>The highest offered version that is at least <see cref="MinimumText"/>.</summary>
    /// <param name="offered">The versions the host names, such as <c>8.3</c>, <c>php8.4</c> or <c>83</c>.</param>
    /// <returns>The host's own name of the highest suitable version, or null when none is.</returns>
    public static string? Highest(IEnumerable<string> offered)
    {
        string? best = null;
        Version? bestVersion = null;
        foreach (var name in offered)
        {
            if (Parse(name) is { } version && version >= Minimum && (bestVersion is null || version > bestVersion))
            {
                best = name;
                bestVersion = version;
            }
        }

        return best;
    }

    /// <summary>Reads the major and minor number of a version name; the host's naming is not fixed, so a name that has none is skipped.</summary>
    /// <param name="name">The version as the host names it.</param>
    /// <returns>The version, or null when the name holds none.</returns>
    private static Version? Parse(string name)
    {
        var match = VersionPattern().Match(name);
        return match.Success
            && int.TryParse(match.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            && int.TryParse(match.Groups["minor"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            ? new Version(major, minor)
            : null;
    }

    /// <summary>A dotted version (<c>8.3</c>, <c>php8.3.12</c>) or a compact one of two digits (<c>php83</c>).</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"(?<major>\d+)\.(?<minor>\d+)|^\D*(?<major>\d)(?<minor>\d)\D*$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
