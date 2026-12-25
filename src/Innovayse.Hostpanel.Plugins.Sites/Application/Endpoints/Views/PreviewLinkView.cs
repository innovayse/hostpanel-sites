namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The link that opens the private preview of a site, or the admin of its live site, in a new tab.</summary>
/// <param name="Url">The link: the address with a signed token, single use.</param>
/// <param name="ExpiresAt">When the link stops being accepted.</param>
internal sealed record PreviewLinkView(string Url, DateTimeOffset ExpiresAt);
