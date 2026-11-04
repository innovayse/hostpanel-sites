namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A version of a site.</summary>
/// <param name="Number">The version's number within the site, from 1.</param>
/// <param name="Message">The commit message, or null.</param>
/// <param name="Status">The check and build status name, as innovayse-sites writes it.</param>
/// <param name="ReleaseId">The release its build produced, or null before one exists.</param>
/// <param name="CreatedAt">When innovayse-sites recorded it, UTC.</param>
internal sealed record VersionInfo(
    int Number, string? Message, string Status, string? ReleaseId, DateTimeOffset CreatedAt);
