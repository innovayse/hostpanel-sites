namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A version of a site.</summary>
/// <param name="Number">Number within the site.</param>
/// <param name="Message">Commit message.</param>
/// <param name="Status">Check and build status.</param>
/// <param name="ReleaseId">The release its build chose, or null.</param>
/// <param name="CreatedAt">When it was recorded.</param>
internal sealed record VersionInfo(int Number, string? Message, string Status, string? ReleaseId, DateTimeOffset CreatedAt);
