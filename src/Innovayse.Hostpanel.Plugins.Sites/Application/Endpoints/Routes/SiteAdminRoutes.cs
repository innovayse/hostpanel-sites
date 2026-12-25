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
/// The route that opens the admin of the live site, where the owner edits the site's content: the site service signs a
/// short-lived, single-use link that signs the owner in, so there is no password to set, send or store.
/// </summary>
internal sealed class SiteAdminRoutes
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger; never handed the link, whose token is a credential, nor the client's address.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SiteAdminRoutes"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    /// <param name="logger">Logger.</param>
    public SiteAdminRoutes(ISitesApi sites, SiteRoutes siteRoutes, ILogger logger)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
        _logger = logger;
    }

    /// <summary>
    /// Issues the link for the client's own address, as the host has it on file. The link comes from another service, so it is
    /// handed on only when it opens the live domain of this client's own site.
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

        if (site.LiveProdRelease is null || site.Prod?.Domain is not { Length: > 0 } domain)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminNotLive);
        }

        var profile = await route.Call.Host.GetProfileAsync(ct);
        if (string.IsNullOrWhiteSpace(profile?.Email))
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminNoEmail);
        }

        PreviewLinkInfo link;
        try
        {
            link = await _sites.IssueAdminLinkAsync(site.Id, profile.Email, ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.SiteNotLive)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminNotLive);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.SiteAdminUnsupported)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminUnsupported);
        }

        if (!PreviewRoutes.Opens(link.Url, domain))
        {
            _logger.LogError("The site service issued an admin link for service {ServiceId} that does not open the site's domain.", route.ServiceId);
            return route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable);
        }

        return RouteContext.Ok(new PreviewLinkView(link.Url, link.ExpiresAt));
    }
}
