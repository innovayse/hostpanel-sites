namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST api/v1/sites</c>.</summary>
/// <param name="Slug">The URL-safe name asked for.</param>
/// <param name="DisplayName">The name the owner gave the site.</param>
/// <param name="OwnerRef">The owner reference, already normalised.</param>
internal sealed record NewSiteBody(string Slug, string DisplayName, string OwnerRef);
