using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application;

/// <summary>
/// The plugin's entry point, built by the host once it is enabled and configured: the fulfilment hooks that grant and
/// take back AI credits, the client and admin routes of the site builder, and the admin status line. It only reads the
/// settings and dispatches; the work is in the classes it hands each call to.
/// </summary>
public sealed class SitesPlugin : IFulfilmentPlugin, IPluginEndpoints, IPluginStatus
{
    /// <summary>The plugin's settings.</summary>
    private readonly IConfiguration _configuration;

    /// <summary>Creates the clients of innovayse-sites and innovayse-ai.</summary>
    private readonly IHttpClientFactory _httpClients;

    /// <summary>Logger; never handed a key or a private key.</summary>
    private readonly ILogger<SitesPlugin> _logger;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SitesPlugin"/> class.</summary>
    /// <param name="configuration">The plugin's settings, under <c>integration:innovayse-sites:*</c>.</param>
    /// <param name="httpClients">Creates the clients of innovayse-sites and innovayse-ai.</param>
    /// <param name="logger">Logger; never handed a key or a private key.</param>
    /// <param name="time">The clock.</param>
    public SitesPlugin(IConfiguration configuration, IHttpClientFactory httpClients, ILogger<SitesPlugin> logger, TimeProvider time)
    {
        _configuration = configuration;
        _httpClients = httpClients;
        _logger = logger;
        _time = time;
    }

    /// <inheritdoc />
    public Task OnInvoicePaidAsync(InvoicePaidContext context, CancellationToken ct) => Credits().PaidAsync(context, ct);

    /// <inheritdoc />
    public Task<RefundAdvice> AdviseRefundAsync(RefundAdviceContext context, CancellationToken ct) => Credits().AdviseAsync(context, ct);

    /// <inheritdoc />
    public Task OnInvoiceRefundedAsync(InvoiceRefundedContext context, CancellationToken ct) => Credits().RefundedAsync(context, ct);

    /// <inheritdoc />
    public Task OnSubscriptionLapsedAsync(SubscriptionLapsedContext context, CancellationToken ct) => Credits().LapsedAsync(context, ct);

    /// <summary>
    /// Dispatches a call the host matched and authorised, by area, method and the declared route template:
    /// unconfigured settings answer 503, an unknown route 404, and a service that fails answers a sentence, never its detail.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        if (PluginSettingsReader.Read(_configuration).Settings is not { } settings)
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.ServiceUnavailable, "plugin.notConfigured");
        }

        var sites = new SitesApi(_httpClients, settings.SitesApi);
        var ai = new AiSitesApi(_httpClients, settings.AiApi, _time);
        var siteRoutes = new SiteRoutes(settings, sites, ai, _logger, _time);
        var adminRoutes = new AdminRoutes(settings, sites, ai, siteRoutes, _logger);
        try
        {
            switch (call.Area, call.Method, call.Route)
            {
                case (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.DashboardCredits):
                    return await adminRoutes.DashboardAsync(call, ct);
                case (PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminOverview):
                    return adminRoutes.Overview(call, await CheckAsync(call.Language, ct));
                case (PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService) when string.IsNullOrWhiteSpace(call.Caller.ClientRef):
                    // Today's host binds no client to an admin call, so whose service this is cannot be verified and the
                    // client's records cannot be read; the panel says so instead of answering "not found" (rules/project.md).
                    return adminRoutes.UnboundService(call);
            }

            var (route, problem) = await RouteContext.ReadAsync(call, settings, _logger, ct);
            if (route is null)
            {
                return problem!;
            }

            var chatRoutes = new ChatRoutes(settings, ai, sites, siteRoutes, new SelectionRoutes(sites, siteRoutes), new TurnResults(sites, _logger), _logger);
            var builderRoutes = new BuilderRoutes(settings, sites, ai, siteRoutes, _logger);
            return (call.Area, call.Method, call.Route) switch
            {
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Site) => await siteRoutes.GetAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Site) => await siteRoutes.CreateAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteVersions) => await siteRoutes.VersionsAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePublish) => await siteRoutes.PublishAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteCredits) => await siteRoutes.CreditsAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteState) => await builderRoutes.StateAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteUndo) => await builderRoutes.UndoAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteSelection) => await new SelectionRoutes(sites, siteRoutes).ResolveAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Chat) => await chatRoutes.SendAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Chat) => await chatRoutes.HistoryAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.ChatReset) => await chatRoutes.ResetAsync(route, ct),
                (PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.ChatStatus) => await chatRoutes.StatusAsync(route, ct),
                (PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService) => await adminRoutes.ServiceAsync(route, ct),
                _ => RouteContext.Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"),
            };
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("{Area} {Method} {Route} failed upstream: {Code} {Status}", call.Area, call.Method, call.Route, ex.Code, ex.Status);
            return RouteContext.Problem(call.Language, HttpStatusCode.BadGateway, "site.unavailable");
        }
    }

    /// <summary>The administrator's status line, in English: <see cref="CheckAsync"/> read for the plugins page.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status report.</returns>
    public Task<PluginStatusReport> GetStatusAsync(CancellationToken ct) => CheckAsync(Texts.DefaultLanguage, ct);

    /// <summary>
    /// The connection check behind both the host's status line and the plugin's own admin overview. Settings first,
    /// then one call to each service with its key: <see cref="PluginHealth.Healthy"/> when both answer,
    /// <see cref="PluginHealth.Unavailable"/> for a bad setting or a refused key, <see cref="PluginHealth.Degraded"/>
    /// for a service that is down or slow. The detail is always set, in the given language.
    /// </summary>
    /// <param name="language">The reader's language.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status report.</returns>
    internal async Task<PluginStatusReport> CheckAsync(string language, CancellationToken ct)
    {
        var read = PluginSettingsReader.Read(_configuration);
        if (read.Settings is not { } settings)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, Texts.Get("status.settings", language, read.InvalidField!));
        }

        return await ProbeAsync(SitesApi.ClientName, () => new SitesApi(_httpClients, settings.SitesApi).WhoAmIAsync(ct), language)
            ?? await ProbeAsync(
                AiSitesApi.ClientName,
                () => new AiSitesApi(_httpClients, settings.AiApi, _time).GetCreditsAsync($"{settings.OwnerPrefix}:status", ct),
                language)
            ?? new PluginStatusReport(PluginHealth.Healthy, Texts.Get("status.connected", language));
    }

    /// <summary>The settings, or a throw naming the field at fault: a hook must never pass as done unconfigured.</summary>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or invalid.</exception>
    private PluginSettings Settings()
    {
        var read = PluginSettingsReader.Read(_configuration);
        return read.Settings ?? throw new InvalidOperationException(Texts.Get("status.settings", null, read.InvalidField!));
    }

    /// <summary>The AI credits side of the fulfilment hooks.</summary>
    /// <returns>The credits fulfilment.</returns>
    private CreditFulfilment Credits()
    {
        var settings = Settings();
        return new CreditFulfilment(settings, new AiSitesApi(_httpClients, settings.AiApi, _time), _logger);
    }

    /// <summary>Calls one service and turns a failure into its status line.</summary>
    /// <param name="service">The service, named in the line.</param>
    /// <param name="call">The call.</param>
    /// <param name="language">The admin's language.</param>
    /// <returns>The failure's line, or null when the service answered.</returns>
    private async Task<PluginStatusReport?> ProbeAsync(string service, Func<Task> call, string language)
    {
        try
        {
            await call();
            return null;
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Status check of {Service} failed: {Code} {Status}", service, ex.Code, ex.Status);
            return ex switch
            {
                { Status: 401 or 403 } => new PluginStatusReport(PluginHealth.Unavailable, Texts.Get("status.refused", language, service)),
                { IsTimeout: true } or { Status: 0 } => new PluginStatusReport(PluginHealth.Degraded, Texts.Get("status.unreachable", language, service)),
                _ => new PluginStatusReport(PluginHealth.Degraded, Texts.Get("status.failed", language, service)),
            };
        }
    }
}
