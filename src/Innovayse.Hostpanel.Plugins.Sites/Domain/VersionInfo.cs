using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A version of a site.</summary>
/// <param name="Number">The version's number within the site, from 1.</param>
/// <param name="Message">The commit message, or null.</param>
/// <param name="Status">The check and build status name, as the site service writes it.</param>
/// <param name="ReleaseId">The release its build produced, or null before one exists.</param>
/// <param name="CreatedAt">When the site service recorded it, UTC.</param>
/// <param name="CheckReport">The last check's report, or null; only the names of its failed checks are ever read.</param>
internal sealed record VersionInfo(
    int Number, string? Message, string Status, string? ReleaseId, DateTimeOffset CreatedAt, JsonElement? CheckReport = null);
