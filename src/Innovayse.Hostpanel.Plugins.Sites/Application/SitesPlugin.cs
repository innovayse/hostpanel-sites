using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application;

/// <summary>
/// The plugin's entry point, built by the host once it is enabled and configured: the client and admin routes of the site
/// builder, the client's AI account, and the admin status line. It reads the
/// settings once, composes the adapters and routes once for the instance, and dispatches; the work is in the classes it
/// hands each call to.
/// </summary>
public sealed class SitesPlugin : IPluginEndpoints, IPluginStatus
{
    /// <summary>The settings, read and checked once, on first use.</summary>
    private readonly Lazy<SettingsRead> _settings;

    /// <summary>What the configured plugin works with, built once on first use; null while the settings are not valid.</summary>
    private readonly Lazy<SitesRuntime?> _runtime;

    /// <summary>Logger; never handed a key or a private key.</summary>
    private readonly ILogger<SitesPlugin> _logger;

    /// <summary>Initializes a new instance of the <see cref="SitesPlugin"/> class.</summary>
    /// <param name="configuration">The plugin's settings, under <c>integration:innovayse-sites:*</c>.</param>
    /// <param name="httpClients">Creates the clients of the site service and the AI service.</param>
    /// <param name="logger">Logger; never handed a key or a private key.</param>
    /// <param name="time">The clock.</param>
    /// <param name="dataProtection">The host's data protection, which encrypts the clients' AI keys.</param>
    public SitesPlugin(
        IConfiguration configuration,
        IHttpClientFactory httpClients,
        ILogger<SitesPlugin> logger,
        TimeProvider time,
        IDataProtectionProvider dataProtection)
    {
        _logger = logger;
        _settings = new Lazy<SettingsRead>(() => PluginSettingsReader.Read(configuration));

        // The host builds a plugin from one configuration, so the adapters and routes are composed once for the instance.
        _runtime = new Lazy<SitesRuntime?>(() => _settings.Value.Settings is { } settings
            ? new SitesRuntime(
                settings,
                new SitesApi(httpClients, settings.SitesApi),
                new AiSitesApi(httpClients, settings.AiApi, time),
                new DataProtectionAiKeyProtector(dataProtection),
                logger,
                time)
            : null);
    }

    /// <summary>
    /// Dispatches a call the host matched and authorised, by area, method and the declared route template:
    /// unconfigured settings answer 503, an unknown route 404, and a service that fails answers a sentence, never its detail.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        if (_runtime.Value is not { } runtime)
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.ServiceUnavailable, "plugin.notConfigured");
        }

        try
        {
            switch (call.Area, call.Method, call.Route)
            {
                case (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.AiAccount):
                    return await runtime.AiAccountRoutes.ReadAsync(call, ct);
                case (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.AiAccount):
                    return await runtime.AiAccountRoutes.ConnectAsync(call, ct);
                case (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.AiAccountDisconnect):
                    return await runtime.AiAccountRoutes.DisconnectAsync(call, ct);
                case (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Dashboard):
                    return await runtime.AdminRoutes.DashboardAsync(call, ct);
                case (PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminOverview):
                    return runtime.AdminRoutes.Overview(call, await CheckAsync(call.Language, ct));
                case (PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService):
                    return await AdminServiceAsync(call, runtime, runtime.AdminRoutes.ServiceAsync, ct);
                case (PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceRollback):
                    return await AdminServiceAsync(call, runtime, runtime.AdminRoutes.RollbackAsync, ct);
                case (PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceAccessAllow):
                    return await AdminServiceAsync(call, runtime, runtime.AdminRoutes.AllowAsync, ct);
                case (PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceAccessRemove):
                    return await AdminServiceAsync(call, runtime, runtime.AdminRoutes.RemoveAccessAsync, ct);
            }

            var read = await RouteContext.ReadAsync(call, runtime.Settings, _logger, ct);
            if (read.Context is not { } route)
            {
                // The AI site tab is shown on every service of a bound product; on one without a site its reads answer a
                // note, never the "no such site" problem (#39).
                return read.OutsideSites && call.Area == PluginArea.Client && call.Method == PluginRouteMethod.Get
                    ? await runtime.SiteRoutes.OutsideAsync(call, read.Reply!, ct)
                    : read.Reply!;
            }

            return (call.Area, call.Method, call.Route) switch
            {
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Site) => await runtime.SiteRoutes.GetAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Site) => await runtime.SiteCreation.CreateAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePreviewLink) => await runtime.PreviewRoutes.LinkAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteAdminLink) => await runtime.SiteAdminRoutes.LinkAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteAdminFrame) => await runtime.SiteAdminRoutes.FrameAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteAdminPreviewFrame) => await runtime.SiteAdminRoutes.PreviewFrameAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SitePreviewFrame) => await runtime.PreviewRoutes.FrameAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteSelection) => await runtime.SelectionRoutes.LookupAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteVersions) => await runtime.SiteRoutes.VersionsAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePublish) => await runtime.SiteRoutes.PublishAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteRedeploy) => await runtime.SiteRoutes.RedeployAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteResync) => await runtime.SiteCreation.ResyncAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteVersionRemove) => await runtime.SiteRoutes.RemoveVersionAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteVersionRestore) => await runtime.SiteRoutes.RestoreVersionAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteState) => await runtime.BuilderRoutes.StateAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteUndo) => await runtime.BuilderRoutes.UndoAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Chat) => await runtime.ChatRoutes.SendAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Chat) => await runtime.ChatRoutes.HistoryAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.ChatReset) => await runtime.ChatRoutes.ResetAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.ChatStatus) => await runtime.ChatRoutes.StatusAsync(route, ct),
                _ => RouteContext.Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"),
            };
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("{Area} {Method} {Route} failed upstream: {Code} {Status} from {Origin}", call.Area, call.Method, call.Route, ex.Code, ex.Status, ex.Origin);

            // Publish, preview, versions and every other call the allow-list can stop: a retry never helps, so not "try again" (#80).
            return ex.Code == UpstreamCodes.LaunchAccessForbidden
                ? RouteContext.Problem(call.Language, HttpStatusCode.Forbidden, TextKeys.SiteLaunchForbidden)
                : RouteContext.Problem(call.Language, HttpStatusCode.BadGateway, TextKeys.SiteUnavailable);
        }
    }

    /// <summary>
    /// Runs an admin route about one service: the host has bound the call to the service's client, so the route reads that
    /// client's records; a call the host bound to no client, or to another service than the route names, is answered not found.
    /// </summary>
    /// <param name="call">The admin call.</param>
    /// <param name="runtime">What the configured plugin works with.</param>
    /// <param name="handle">The route.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The reply.</returns>
    private async Task<PluginReply> AdminServiceAsync(
        PluginCall call, SitesRuntime runtime, Func<RouteContext, CancellationToken, Task<PluginReply>> handle, CancellationToken ct)
    {
        var read = RouteContext.ReadAdmin(call, runtime.Settings, _logger);
        return read.Context is { } route ? await handle(route, ct) : read.Reply!;
    }

    /// <summary>The administrator's status line, in English: <see cref="CheckAsync"/> read for the plugins page.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status report.</returns>
    public Task<PluginStatusReport> GetStatusAsync(CancellationToken ct) => CheckAsync(Texts.DefaultLanguage, ct);

    /// <summary>
    /// The connection check behind both the host's status line and the plugin's own admin overview. Settings first,
    /// then one key check of each service: <see cref="PluginHealth.Healthy"/> when both answer,
    /// <see cref="PluginHealth.Unavailable"/> for a bad setting or a refused key, <see cref="PluginHealth.Degraded"/>
    /// for a service that is down or slow. The detail is always set, in the given language.
    /// </summary>
    /// <param name="language">The reader's language.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status report.</returns>
    internal async Task<PluginStatusReport> CheckAsync(string language, CancellationToken ct)
    {
        if (_runtime.Value is not { } runtime)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, Texts.Get(TextKeys.StatusSettings, language, _settings.Value.InvalidField!));
        }

        return await ProbeAsync(SitesApi.ClientName, TextKeys.StatusServiceSites, runtime.Sites.WhoAmIAsync, language, ct)
            ?? await ProbeAsync(AiSitesApi.ClientName, TextKeys.StatusServiceAi, runtime.Ai.CheckAccessAsync, language, ct)
            ?? new PluginStatusReport(PluginHealth.Healthy, Texts.Get(TextKeys.StatusConnected, language));
    }

    /// <summary>Calls one service and turns a failure into its status line.</summary>
    /// <param name="service">The service's client name, for the log.</param>
    /// <param name="serviceText">The key of the service's name in the line.</param>
    /// <param name="call">The call.</param>
    /// <param name="language">The admin's language.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The failure's line, or null when the service answered.</returns>
    private async Task<PluginStatusReport?> ProbeAsync(
        string service, string serviceText, Func<CancellationToken, Task> call, string language, CancellationToken ct)
    {
        try
        {
            await call(ct);
            return null;
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Status check of {Service} failed: {Code} {Status} from {Origin}", service, ex.Code, ex.Status, ex.Origin);
            var name = Texts.Get(serviceText, language);
            return ex switch
            {
                { Status: 401 or 403 } => new PluginStatusReport(PluginHealth.Unavailable, Texts.Get(TextKeys.StatusRefused, language, name)),
                { IsTimeout: true } or { Status: 0 } => new PluginStatusReport(PluginHealth.Degraded, Texts.Get(TextKeys.StatusUnreachable, language, name)),
                _ => new PluginStatusReport(PluginHealth.Degraded, Texts.Get(TextKeys.StatusFailed, language, name)),
            };
        }
    }
}
