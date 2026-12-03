using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>Reads a version's check report: whether each check passed and its name, never its output.</summary>
internal static class VersionChecks
{
    /// <summary>The report's member listing the checks.</summary>
    private const string ChecksMember = "checks";

    /// <summary>A check's member saying whether it passed.</summary>
    private const string OkMember = "ok";

    /// <summary>A check's member naming it.</summary>
    private const string NameMember = "name";

    /// <summary>The sentence of each check the runner reports; a check not listed reads as the general reason.</summary>
    private static readonly Dictionary<string, string> CheckReasons = new(StringComparer.Ordinal)
    {
        ["site-json"] = TextKeys.ReasonSiteData,
        ["php-lint"] = TextKeys.ReasonCode,
        ["phpstan"] = TextKeys.ReasonCode,
        ["tests"] = TextKeys.ReasonTests,
        ["path-allowlist"] = TextKeys.ReasonPolicy,
        ["composer-unchanged"] = TextKeys.ReasonPolicy,
        ["forbidden-calls"] = TextKeys.ReasonPolicy,
        ["migration-lint"] = TextKeys.ReasonPolicy,
        ["scoped-edit"] = TextKeys.ReasonScope,
    };

    /// <summary>How many of a version's checks passed, in the reader's language.</summary>
    /// <param name="version">The version.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The sentence, or null when the version has no report to read.</returns>
    public static string? Summary(VersionInfo version, string? language)
    {
        var checks = Checks(version);
        return checks.Count == 0
            ? null
            : Texts.Get(TextKeys.ChecksSummary, language, checks.Count(IsPassed), checks.Count);
    }

    /// <summary>The sentence keys of the failed checks, without repeats, in the report's order.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The keys; the general reason when the report names no known failed check.</returns>
    public static IReadOnlyList<string> FailedReasons(VersionInfo version)
    {
        var reasons = Checks(version)
            .Where(check => !IsPassed(check))
            .Select(check => check.TryGetProperty(NameMember, out var name) ? name.GetString() : null)
            .Select(name => name is not null && CheckReasons.TryGetValue(name, out var key) ? key : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return reasons.Count == 0 ? [TextKeys.ReasonOther] : reasons;
    }

    /// <summary>The checks of a report, those that are objects.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The checks; none for a missing or odd report.</returns>
    private static List<JsonElement> Checks(VersionInfo version) =>
        version.CheckReport is { ValueKind: JsonValueKind.Object } report
        && report.TryGetProperty(ChecksMember, out var checks)
        && checks.ValueKind == JsonValueKind.Array
            ? checks.EnumerateArray().Where(check => check.ValueKind == JsonValueKind.Object).ToList()
            : [];

    /// <summary>Whether a check says it passed; anything but a plain true is not a pass.</summary>
    /// <param name="check">The check.</param>
    /// <returns>True for <c>ok: true</c>.</returns>
    private static bool IsPassed(JsonElement check) =>
        check.TryGetProperty(OkMember, out var ok) && ok.ValueKind == JsonValueKind.True;
}
