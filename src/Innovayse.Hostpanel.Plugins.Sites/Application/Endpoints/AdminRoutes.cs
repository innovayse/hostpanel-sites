using System.Reflection;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The client's dashboard card and the admin pages: the overview (connection, products, version; keys only as
/// "configured") and the site panel of one service, read from that service's client's records.
/// </summary>
internal sealed class AdminRoutes
{
    /// <summary>The panel's status when the host bound no client to the admin call.</summary>
    public const string UnboundStatus = "unbound";

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-sites.</summary>
    private readonly ISitesApi _sites;

    /// <summary>innovayse-ai.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Reads the site behind a service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AdminRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">innovayse-sites.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="siteRoutes">Reads the site behind a service.</param>
    /// <param name="logger">Logger.</param>
    public AdminRoutes(PluginSettings settings, ISitesApi sites, IAiSitesApi ai, SiteRoutes siteRoutes, ILogger logger)
    {
        _settings = settings;
        _sites = sites;
        _ai = ai;
        _siteRoutes = siteRoutes;
        _logger = logger;
    }

    /// <summary>The caller's AI credits and how many of its live services have a site; a client area call always has a client.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The card.</returns>
    public async Task<PluginReply> DashboardAsync(PluginCall call, CancellationToken ct)
    {
        var clientRef = call.Caller.ClientRef
            ?? throw new InvalidOperationException("The host sent a client area call without a client, which its contract forbids.");
        var credits = await _ai.GetCreditsAsync(OwnerRef.FromClientRef(_settings.OwnerPrefix, clientRef), ct);
        var links = new SiteLinks(call.Store, _logger);
        var sites = 0;
        foreach (var service in (await call.Host.ListServicesAsync(ct)).Where(service => _settings.ProdProductIds.Contains(service.ProductId)))
        {
            sites += await links.SiteAsync(service.Id, ct) is { State: SiteState.Ready } ? 1 : 0;
        }

        return RouteContext.Ok(new { available = Math.Max(0m, Math.Floor(credits.Available)), sites });
    }

    /// <summary>The admin overview.</summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The connection check, already read in the call's language.</param>
    /// <returns>The overview.</returns>
    public PluginReply Overview(PluginCall call, PluginStatusReport status)
    {
        var version = typeof(AdminRoutes).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        return RouteContext.Ok(new
        {
            connection = status.Detail,
            sitesApi = _settings.SitesApi.BaseUrl.ToString(),
            aiApi = _settings.AiApi.BaseUrl.ToString(),
            keys = Texts.Get("admin.keysConfigured", call.Language),
            products = $"live {string.Join(", ", _settings.ProdProductIds)} · stage {string.Join(", ", _settings.StageProductIds)} · credits {string.Join(", ", _settings.CreditsProductIds)} / {_settings.CreditsSku}",
            version,
        });
    }

    /// <summary>
    /// The admin service panel when the host binds no client to the call, which is every admin call today: the plugin cannot
    /// verify whose service it is nor read that client's records, so it shows an explicit notice and no site rather than
    /// guessing or answering "not found".
    /// </summary>
    /// <param name="call">The admin call, without a client.</param>
    /// <returns><c>status: unbound</c>, the notice in the caller's language and no versions.</returns>
    public PluginReply UnboundService(PluginCall call)
    {
        return RouteContext.Ok(new
        {
            status = UnboundStatus,
            notice = Texts.Get("admin.serviceUnbound", call.Language),
            versions = Array.Empty<object>(),
        });
    }

    /// <summary>The site of one service, for its admin panel.</summary>
    /// <param name="route">The route context, bound by the host to the service's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site's status, domain and latest versions, or <c>status: none</c>.</returns>
    public async Task<PluginReply> ServiceAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? RouteContext.Ok(new { status = "none" });
        }

        var versions = await _sites.ListVersionsAsync(site.Id, 1, 5, ct);
        return RouteContext.Ok(new
        {
            status = site.Status,
            domain = site.Prod?.Domain,
            versions = versions.Items.Select(version => new { version.Number, version.Status, version.CreatedAt }).ToList(),
        });
    }
}
