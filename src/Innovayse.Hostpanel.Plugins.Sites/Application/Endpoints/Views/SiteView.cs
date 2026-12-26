using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The site of a service as the client sees it: no host, user, key, site id or owner.</summary>
/// <param name="HasSite">Always true: a service without a site answers <c>hasSite: false</c> alone.</param>
/// <param name="Status">The status the site service reports.</param>
/// <param name="StatusText">The status in the reader's language.</param>
/// <param name="Name">The site's display name.</param>
/// <param name="ProdUrl">The live address, or null while no version is live.</param>
/// <param name="Domain">The live domain, if any.</param>
/// <param name="Nameservers">The name servers a domain is pointed at.</param>
/// <param name="LastVersion">The number of the newest version.</param>
/// <param name="LivePreview">Whether a version is live on the preview.</param>
/// <param name="LiveProd">Whether a version is live on the live site.</param>
/// <param name="Message">The sentence a form shows after it changed the site; left out of a plain read.</param>
internal sealed record SiteView(
    bool HasSite,
    string Status,
    string StatusText,
    string Name,
    string? ProdUrl,
    string? Domain,
    IReadOnlyList<NameserverView> Nameservers,
    int LastVersion,
    bool LivePreview,
    bool LiveProd,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Message);
