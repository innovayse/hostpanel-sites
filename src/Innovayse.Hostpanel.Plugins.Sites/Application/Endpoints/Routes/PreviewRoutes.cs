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
/// opens it in a new tab; the builder's preview block also frames one, read by <see cref="FrameAsync"/>, so the reader can
/// select elements on it. The preview is served in the client's own hosting account.
/// </summary>
internal sealed class PreviewRoutes
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Allows the client portal to frame the preview.</summary>
    private readonly PreviewFraming _framing;

    /// <summary>Logger; never handed the link, whose token is a credential.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PreviewRoutes"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    /// <param name="framing">Allows the client portal to frame the preview.</param>
    /// <param name="logger">Logger.</param>
    public PreviewRoutes(ISitesApi sites, SiteRoutes siteRoutes, PreviewFraming framing, ILogger logger)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
        _framing = framing;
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
        var (link, problem) = await IssueAsync(route, framed: false, ct);
        return problem ?? RouteContext.Ok(link!);
    }

    /// <summary>
    /// The address the builder's preview block frames: a fresh single-use link, under the same checks as <see cref="LinkAsync"/>.
    /// A preview that cannot be opened now answers a null address, which the block shows as empty, never a problem. Before the
    /// link is issued, the site service is told the client portal's origin when the site does not carry it yet, since the
    /// preview refuses to be framed by any other.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ url }</c>.</returns>
    public async Task<PluginReply> FrameAsync(RouteContext route, CancellationToken ct)
    {
        var (link, _) = await IssueAsync(route, framed: true, ct);
        return RouteContext.Ok(new PreviewFrameView(link?.Url));
    }

    /// <summary>Issues a link to the preview after every check, or the problem that stopped it.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="framed">Whether the link is for the builder's frame, which needs the client portal allowed to frame the preview.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link, or the problem.</returns>
    private async Task<(PreviewLinkView? Link, PluginReply? Problem)> IssueAsync(RouteContext route, bool framed, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.SiteSuspended));
        }

        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return (null, problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound"));
        }

        if (site.Prod?.PreviewDomain is not { Length: > 0 } previewDomain)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady));
        }

        if (framed && !await _framing.AllowAsync(route, site, ct))
        {
            return (null, route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable));
        }

        PreviewLinkInfo link;
        try
        {
            link = await _sites.IssuePreviewLinkAsync(site.Id, ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.PreviewNotConfigured)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady));
        }

        if (!Opens(link.Url, previewDomain))
        {
            _logger.LogError("The site service issued a preview link for service {ServiceId} that does not open the site's preview domain.", route.ServiceId);
            return (null, route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable));
        }

        return (new PreviewLinkView(link.Url, link.ExpiresAt), null);
    }

    /// <summary>Whether a link opens exactly one domain: an absolute address of an allowed scheme and that host, with no user info.</summary>
    /// <param name="url">The link the site service issued.</param>
    /// <param name="domain">The preview or live domain of the client's own site.</param>
    /// <returns>True when the link may be handed to the browser.</returns>
    internal static bool Opens(string url, string domain) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address)
        && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == SiteRoutes.SchemeOf(domain))
        && string.IsNullOrEmpty(address.UserInfo)
        && string.Equals(address.IdnHost, domain, StringComparison.OrdinalIgnoreCase);
}
