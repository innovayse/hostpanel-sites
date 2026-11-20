namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One version of a site, for the admin service panel.</summary>
/// <param name="Number">The version number.</param>
/// <param name="Status">Its check and build status in the reader's language, or as the site service reports it when the plugin has no words for it.</param>
/// <param name="CreatedAt">When it was made.</param>
internal sealed record AdminVersionView(int Number, string Status, DateTimeOffset CreatedAt);
