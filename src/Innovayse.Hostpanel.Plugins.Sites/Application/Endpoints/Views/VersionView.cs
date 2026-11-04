namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One version of a site, as the client sees it.</summary>
/// <param name="Number">The version number.</param>
/// <param name="Message">What changed.</param>
/// <param name="Status">Where it runs, or its build status, in the reader's language.</param>
/// <param name="CreatedAt">When it was made.</param>
internal sealed record VersionView(int Number, string? Message, string Status, DateTimeOffset CreatedAt);
