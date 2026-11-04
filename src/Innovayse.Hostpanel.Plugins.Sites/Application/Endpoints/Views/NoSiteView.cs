namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A service without a site, as the client sees it.</summary>
/// <param name="HasSite">Always false.</param>
/// <param name="Status">Always <see cref="SiteStatuses.None"/>.</param>
/// <param name="StatusText">The status in the reader's language.</param>
/// <param name="Nameservers">The name servers a domain is pointed at.</param>
internal sealed record NoSiteView(bool HasSite, string Status, string StatusText, IReadOnlyList<NameserverView> Nameservers);
