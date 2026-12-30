using System.Net;
using System.Reflection;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The client's dashboard card and the admin pages: the overview (status and version), and the site panel of one
/// service with the live site's rollback and the client's access to the builder, all about the service's own client, whom the host binds to the call.
/// </summary>
internal sealed class AdminRoutes
{
    /// <summary>The page of versions the admin service panel reads: the first one.</summary>
    private const int VersionsPage = 1;

    /// <summary>How many of the latest versions the admin service panel shows.</summary>
    private const int VersionsShown = 5;

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the clients' credits.</summary>
    private readonly CreditRoutes _credits;

    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>The panel routes of the AI service.</summary>
    private readonly IPanelApi _panel;

    /// <summary>Reads the site behind a service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AdminRoutes"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="credits">Reads the clients' credits.</param>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="panel">The panel routes of the AI service.</param>
    /// <param name="siteRoutes">Reads the site behind a service.</param>
    /// <param name="logger">Logger.</param>
    public AdminRoutes(
        ISitesApi sites, CreditRoutes credits, PanelStore store, IPanelApi panel, SiteRoutes siteRoutes, ILogger logger)
    {
        _sites = sites;
        _credits = credits;
        _store = store;
        _panel = panel;
        _siteRoutes = siteRoutes;
        _logger = logger;
    }

    /// <summary>
    /// The client's AI credits and how many of its services have a site; a client area call always
    /// has a client.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The card.</returns>
    public async Task<PluginReply> DashboardAsync(PluginCall call, CancellationToken ct)
    {
        var services = await call.Host.ListServicesAsync(ct);

        // Every client opens the dashboard: the gift is for one who has a service to build a site on.
        var credits = await _credits.BalanceAsync(call, ct, welcome: services.Count > 0);
        var links = new SiteLinks(call.Store, _logger);
        var sites = 0;
        foreach (var service in services)
        {
            sites += await links.SiteAsync(service.Id, ct) is { State: SiteState.Ready } ? 1 : 0;
        }

        return RouteContext.Ok(new DashboardView(
            sites,
            credits is { } left ? CreditNumbers.Whole(left, call.Language) : Texts.Get(TextKeys.CreditsUnreadable, call.Language)));
    }

    /// <summary>The admin overview.</summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The connection check, already read in the call's language.</param>
    /// <returns>The overview.</returns>
    public PluginReply Overview(PluginCall call, PluginStatusReport status)
    {
        var connected = status.Health == PluginHealth.Healthy;
        var language = call.Language;
        return RouteContext.Ok(new AdminOverviewView(
            Status: Texts.Get(connected ? TextKeys.AdminStatusConnected : TextKeys.AdminStatusNotConnected, language),
            Connected: connected,
            Problem: connected ? string.Empty : status.Detail ?? string.Empty,
            Version: SemanticVersion(
                typeof(AdminRoutes).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                Texts.Get(TextKeys.AdminVersionUnknown, language))));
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

    /// <summary>The site of one service, for its admin panel.</summary>
    /// <param name="route">The route context of an admin call, bound by the host to the service's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site's status, domain and latest versions, or <c>status: none</c>; and whether the builder is open for the client.</returns>
    public async Task<PluginReply> ServiceAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null)
        {
            return problem;
        }

        var admitted = await AdmittedAsync(route, ct);
        var versions = site is null ? null : await _sites.ListVersionsAsync(site.Id, VersionsPage, VersionsShown, ct);
        return RouteContext.Ok(new AdminServiceView(
            Status: site?.Status ?? SiteStatuses.None,
            Domain: site?.Prod?.Domain,
            Versions: versions?.Items.Select(version => version.ToAdminView(SiteRoutes.VersionStatusText(version.Status, route.Language))).ToList(),
            LaunchRefused: site is null && admitted == false && await route.Links.LaunchRefusedAsync(route.ServiceId, ct) is not null,
            Access: Texts.Get(
                admitted switch
                {
                    true => TextKeys.AdminAccessOpen,
                    false => TextKeys.AdminAccessClosed,
                    null => TextKeys.AdminAccessUnknown,
                },
                route.Language),
            CanAllow: admitted == false,
            CanRemove: admitted == true,
            Credits: await CreditsAsync(route, ct)));
    }

    /// <summary>Opens the site builder for the service's client: puts them on the site service's launch allow-list.</summary>
    /// <param name="route">The route context of an admin call, bound by the host to the service's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmation; the same for a client already admitted.</returns>
    public async Task<PluginReply> AllowAsync(RouteContext route, CancellationToken ct)
    {
        await _sites.AllowOwnerAsync(route.Owner, ct);
        await route.Links.ForgetLaunchRefusedAsync(route.ServiceId, ct);
        _logger.LogInformation("The site builder was opened for the client of service {ServiceId} by an administrator's call.", route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.AdminAccessAllowed, route.Language)));
    }

    /// <summary>
    /// Closes the site builder for the service's client: takes them off the site service's launch allow-list. Their published
    /// sites stay live; they can no longer be changed or published.
    /// </summary>
    /// <param name="route">The route context of an admin call, bound by the host to the service's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmation; the same for a client not admitted.</returns>
    public async Task<PluginReply> RemoveAccessAsync(RouteContext route, CancellationToken ct)
    {
        await _sites.RemoveAllowedOwnerAsync(route.Owner, ct);
        _logger.LogInformation("The site builder was closed for the client of service {ServiceId} by an administrator's call.", route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.AdminAccessRemoved, route.Language)));
    }

    /// <summary>The credits the service's client has left; a balance that cannot be read never hides the rest of the panel.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The whole credits, or empty.</returns>
    private async Task<string> CreditsAsync(RouteContext route, CancellationToken ct)
    {
        if (await _store.ConnectionAsync(ct) is not { } connection)
        {
            return string.Empty;
        }

        try
        {
            var client = await _panel.ClientAsync(connection.Key, route.Owner, ct);
            return CreditNumbers.Whole(client.Remaining, route.Language);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The credits of the client of service {ServiceId} could not be read: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            return string.Empty;
        }
    }

    /// <summary>Whether the service's client is on the launch allow-list; a list that cannot be read never hides the rest of the panel.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True or false, or null when the site service did not say.</returns>
    private async Task<bool?> AdmittedAsync(RouteContext route, CancellationToken ct)
    {
        try
        {
            return await _sites.IsOwnerAllowedAsync(route.Owner, ct);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The builder access of the client of service {ServiceId} could not be read: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            return null;
        }
    }

    /// <summary>
    /// Puts the live site of one service back to the version that was live before the current one, for support. The version
    /// the live site shows now is named to the site service as the one meant to be undone, so a site that moved on meanwhile
    /// (a publish by the owner) is not rolled back by a stale page; the database is never restored.
    /// </summary>
    /// <param name="route">The route context of an admin call, bound by the host to the service's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmation, or why nothing was rolled back.</returns>
    public async Task<PluginReply> RollbackAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        var live = site.LiveProdRelease is { } release ? await _sites.FindVersionByReleaseAsync(site.Id, release, ct) : null;
        if (live is null)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.AdminRollbackNothing);
        }

        try
        {
            await _sites.RollbackProdAsync(site.Id, live.Number, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
        {
            return ex.Code switch
            {
                UpstreamCodes.DeploymentInProgress => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                UpstreamCodes.RollbackVersionMoved => route.Problem(HttpStatusCode.Conflict, TextKeys.AdminRollbackStale),
                _ => route.Problem(HttpStatusCode.Conflict, TextKeys.AdminRollbackNothing),
            };
        }

        _logger.LogInformation("The live site of service {ServiceId} is going back a version by an administrator's call.", route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.AdminRollbackStarted, route.Language)));
    }
}
