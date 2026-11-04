namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST internal/sites/credits/grant</c>.</summary>
/// <param name="OwnerRef">The owner reference, already normalised.</param>
/// <param name="Credits">The credits the invoice bought.</param>
/// <param name="ExternalRef">The invoice reference; a replay with the same one answers the same grant.</param>
/// <param name="PackageCode">The credit package sold.</param>
internal sealed record GrantBody(string OwnerRef, decimal Credits, string ExternalRef, string PackageCode);
