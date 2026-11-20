using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The route that opens a site's private preview: the site service signs a short-lived, single-use link, and the builder
/// opens it in a new tab. The preview is served in the client's own hosting account, so the plugin never frames it.
/// </summary>
internal sealed class PreviewRoutes
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger; never handed the link, whose token is a credential.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PreviewRoutes"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    /// <param name="logger">Logger.</param>
    public PreviewRoutes(ISitesApi sites, SiteRoutes siteRoutes, ILogger logger)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
        _logger = logger;
    }

    /// <summary>
    /// Issues the link to the preview. The address comes from another service, so it is opened only when its host is the
    /// preview domain of this client's own site, its scheme is https (or the plain http a dev domain is served on) and it
    /// carries no user info; anything else is refused, never passed on to a browser.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link and its expiry, or a problem.</returns>
    public async Task<PluginReply> LinkAsync(RouteContext route, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteSuspended);
        }

        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        if (site.Prod?.PreviewDomain is not { Length: > 0 } previewDomain)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady);
        }

        PreviewLinkInfo link;
        try
        {
            link = await _sites.IssuePreviewLinkAsync(site.Id, ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.PreviewNotConfigured)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady);
        }

        if (!Opens(link.Url, previewDomain))
        {
            _logger.LogError("The site service issued a preview link for service {ServiceId} that does not open the site's preview domain.", route.ServiceId);
            return route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable);
        }

        return RouteContext.Ok(new PreviewLinkView(link.Url, link.ExpiresAt));
    }

    /// <summary>Whether a link opens exactly the preview domain: an absolute address of an allowed scheme and that host, with no user info.</summary>
    /// <param name="url">The link the site service issued.</param>
    /// <param name="previewDomain">The preview domain of the client's own site.</param>
    /// <returns>True when the link may be handed to the browser.</returns>
    private static bool Opens(string url, string previewDomain) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address)
        && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == SiteRoutes.SchemeOf(previewDomain))
        && string.IsNullOrEmpty(address.UserInfo)
        && string.Equals(address.IdnHost, previewDomain, StringComparison.OrdinalIgnoreCase);
}
