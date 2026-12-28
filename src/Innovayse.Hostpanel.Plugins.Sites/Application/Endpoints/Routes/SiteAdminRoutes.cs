using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The routes that open the admin of the site, where the owner edits its content: the site service signs a short-lived,
/// single-use link that signs the owner in, so there is no password to set, send or store. For the live site, one link opens
/// in a new tab and another, read by <see cref="FrameAsync"/>, inside the builder; the admin of the private preview opens
/// inside the builder only, read by <see cref="PreviewFrameAsync"/>.
/// </summary>
internal sealed class SiteAdminRoutes
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Allows the client portal to frame the preview, which the preview's admin is served on.</summary>
    private readonly PreviewFraming _framing;

    /// <summary>The client portal's origin, the one that may frame the admin, or null when the host names no https portal.</summary>
    private readonly string? _frameOrigin;

    /// <summary>Logger; never handed the link, whose token is a credential, nor the client's address.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SiteAdminRoutes"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    /// <param name="framing">Allows the client portal to frame the preview.</param>
    /// <param name="frameOrigin">The client portal's origin (see <see cref="FrameOrigin"/>), or null when the admin cannot be framed.</param>
    /// <param name="logger">Logger.</param>
    public SiteAdminRoutes(ISitesApi sites, SiteRoutes siteRoutes, PreviewFraming framing, string? frameOrigin, ILogger logger)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
        _framing = framing;
        _frameOrigin = frameOrigin;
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
        var (link, problem) = await IssueAsync(route, SiteEnvironment.Prod, frameOrigin: null, ct);
        return problem ?? RouteContext.Ok(link!);
    }

    /// <summary>
    /// The address the builder's preview block frames the admin from: a fresh single-use link, under the same checks as
    /// <see cref="LinkAsync"/>, that names the client portal as the one origin allowed to frame it. An admin that cannot be
    /// opened now answers a null address, which the block shows as empty, never a problem.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ url }</c>.</returns>
    public Task<PluginReply> FrameAsync(RouteContext route, CancellationToken ct) => FramedAsync(route, SiteEnvironment.Prod, ct);

    /// <summary>
    /// The address the builder's preview block frames the admin of the private preview from, under the same checks as
    /// <see cref="FrameAsync"/>, read against the version and the domain of the preview. The client portal is first allowed
    /// to frame the preview, as for the preview itself.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ url }</c>.</returns>
    public Task<PluginReply> PreviewFrameAsync(RouteContext route, CancellationToken ct) => FramedAsync(route, SiteEnvironment.Preview, ct);

    /// <summary>A framed link to the admin of one environment; a null address when it cannot be opened now.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="environment">The preview or the live site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ url }</c>.</returns>
    private async Task<PluginReply> FramedAsync(RouteContext route, SiteEnvironment environment, CancellationToken ct)
    {
        if (_frameOrigin is null)
        {
            return RouteContext.Ok(new PreviewFrameView(null));
        }

        var (link, _) = await IssueAsync(route, environment, _frameOrigin, ct);
        return RouteContext.Ok(new PreviewFrameView(link?.Url));
    }

    /// <summary>Issues a link to the admin after every check, or the problem that stopped it.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="environment">The preview or the live site.</param>
    /// <param name="frameOrigin">The origin that may frame the admin, or null for a link opened in a tab.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link, or the problem.</returns>
    private async Task<(PreviewLinkView? Link, PluginReply? Problem)> IssueAsync(
        RouteContext route, SiteEnvironment environment, string? frameOrigin, CancellationToken ct)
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

        var preview = environment == SiteEnvironment.Preview;
        var release = preview ? site.LivePreviewRelease : site.LiveProdRelease;
        var domain = preview ? site.Prod?.PreviewDomain : site.Prod?.Domain;

        // What is missing is said in the words of the environment asked for.
        var notReady = preview ? TextKeys.PreviewNotReady : TextKeys.SiteAdminNotLive;
        if (release is null || string.IsNullOrEmpty(domain))
        {
            return (null, route.Problem(HttpStatusCode.Conflict, notReady));
        }

        var profile = await route.Call.Host.GetProfileAsync(ct);
        if (string.IsNullOrWhiteSpace(profile?.Email))
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminNoEmail));
        }

        if (preview && !await _framing.AllowAsync(route, site, ct))
        {
            return (null, route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable));
        }

        PreviewLinkInfo link;
        try
        {
            link = await _sites.IssueAdminLinkAsync(site.Id, profile.Email, frameOrigin, environment, ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.SiteNotLive)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, notReady));
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.PreviewNotConfigured)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady));
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.SiteAdminUnsupported)
        {
            return (null, route.Problem(HttpStatusCode.Conflict, TextKeys.SiteAdminUnsupported));
        }

        if (!PreviewRoutes.Opens(link.Url, domain))
        {
            _logger.LogError("The site service issued an admin link for service {ServiceId} that does not open the {Environment} domain of its site.", route.ServiceId, environment);
            return (null, route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable));
        }

        return (new PreviewLinkView(link.Url, link.ExpiresAt), null);
    }
}
