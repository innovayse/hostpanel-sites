using System.Globalization;
using System.Reflection;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The client's dashboard card and the admin pages: the overview (status, version, products) and the site panel of one service, read from that service's client's records.
/// </summary>
internal sealed class AdminRoutes
{
    /// <summary>The page of versions the admin service panel reads: the first one.</summary>
    private const int VersionsPage = 1;

    /// <summary>How many of the latest versions the admin service panel shows.</summary>
    private const int VersionsShown = 5;

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>The AI service.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Reads the site behind a service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AdminRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="ai">The AI service.</param>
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

        return RouteContext.Ok(new DashboardView(credits.WholeAvailable(), sites));
    }

    /// <summary>The admin overview.</summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The connection check, already read in the call's language.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The overview.</returns>
    public async Task<PluginReply> OverviewAsync(PluginCall call, PluginStatusReport status, CancellationToken ct)
    {
        var connected = status.Health == PluginHealth.Healthy;
        var language = call.Language;
        var none = Texts.Get(TextKeys.AdminStartCreditsNone, language);
        var names = await ProductNamesAsync(call.Host, _settings.ProdProductIds.Union(_settings.CreditsProductIds), ct);
        var products = Rows(_settings.ProdProductIds, TextKeys.AdminPurposeHosting, language, none, names)
            .Concat(Rows(_settings.CreditsProductIds, TextKeys.AdminPurposeCredits, language, none, names))
            .ToList();
        return RouteContext.Ok(new AdminOverviewView(
            Status: Texts.Get(connected ? TextKeys.AdminStatusConnected : TextKeys.AdminStatusNotConnected, language),
            Connected: connected,
            Problem: connected ? string.Empty : status.Detail ?? string.Empty,
            Version: SemanticVersion(
                typeof(AdminRoutes).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                Texts.Get(TextKeys.AdminVersionUnknown, language)),
            HostingProducts: _settings.ProdProductIds.Count,
            CreditsPacks: _settings.CreditsProductIds.Count,
            Products: products));
    }

    /// <summary>The semantic version of an informational version, without its <c>+build</c> metadata (the commit).</summary>
    /// <param name="informational">The assembly's informational version, or null.</param>
    /// <param name="unknown">The word shown when there is no version.</param>
    /// <returns>The version, or <paramref name="unknown"/>.</returns>
    internal static string SemanticVersion(string? informational, string unknown)
    {
        var version = informational?.Split('+')[0].Trim();
        return string.IsNullOrEmpty(version) ? unknown : version;
    }

    /// <summary>The names of products, read from a host that offers its catalog; none from an older host.</summary>
    /// <param name="host">The host the admin call came through.</param>
    /// <param name="ids">The product ids.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The name of each product the host knows, by id.</returns>
    private static async Task<Dictionary<int, string>> ProductNamesAsync(IPluginHostApi host, IEnumerable<int> ids, CancellationToken ct)
    {
        var names = new Dictionary<int, string>();
        if (host is not IPluginHostCatalogApi catalog)
        {
            return names;
        }

        foreach (var batch in ids.Distinct().Order().Chunk(IPluginHostCatalogApi.MaxProductIds))
        {
            foreach (var product in await catalog.GetProductsAsync(batch, ct))
            {
                if (!string.IsNullOrWhiteSpace(product.Name))
                {
                    names[product.Id] = product.Name;
                }
            }
        }

        return names;
    }

    /// <summary>The table rows of one kind of product, in id order.</summary>
    /// <param name="ids">The product ids.</param>
    /// <param name="purposeKey">The text key of what they are used for.</param>
    /// <param name="language">The admin's language.</param>
    /// <param name="none">The word for no start credits.</param>
    /// <param name="names">The product names the host gave, by id.</param>
    /// <returns>One row for each id, named by its product or <c>#id</c> when the host gave no name.</returns>
    private IEnumerable<AdminProductView> Rows(
        IEnumerable<int> ids, string purposeKey, string language, string none, IReadOnlyDictionary<int, string> names) =>
        ids.Order().Select(id => new AdminProductView(
            names.TryGetValue(id, out var name) ? name : string.Create(CultureInfo.InvariantCulture, $"#{id}"),
            Texts.Get(purposeKey, language),
            _settings.StartCredits.TryGetValue(id, out var credits)
                ? Texts.Get(TextKeys.AdminStartCreditsValue, language, credits.ToString(CultureInfo.InvariantCulture))
                : none));

    /// <summary>
    /// The admin service panel when the host binds no client to the call, which is every admin call today: the plugin cannot
    /// verify whose service it is nor read that client's records, so it shows an explicit notice and no site rather than
    /// guessing or answering "not found".
    /// </summary>
    /// <param name="call">The admin call, without a client.</param>
    /// <returns><c>status: unbound</c>, the notice in the caller's language and no versions.</returns>
    public PluginReply UnboundService(PluginCall call)
    {
        return RouteContext.Ok(new AdminServiceView(
            SiteStatuses.Unbound, Domain: null, Notice: Texts.Get(TextKeys.AdminServiceUnbound, call.Language), Versions: []));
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
            return problem ?? RouteContext.Ok(new AdminServiceView(SiteStatuses.None, Domain: null, Notice: null, Versions: null));
        }

        var versions = await _sites.ListVersionsAsync(site.Id, VersionsPage, VersionsShown, ct);
        return RouteContext.Ok(new AdminServiceView(
            site.Status, site.Prod?.Domain, Notice: null, versions.Items.Select(version => version.ToAdminView(SiteRoutes.VersionStatusText(version.Status, route.Language))).ToList()));
    }
}
