using System.Net;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.SDK.Plugins.Fulfilment;
using Innovayse.SDK.Plugins.Lifecycle;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Sites.HostpanelPlugin;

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
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(httpClients);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(time);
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
    /// Dispatches a route the host has authorised: unconfigured settings answer 503, an unknown route 404, and a
    /// service that fails answers a sentence, never its detail.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (PluginSettings.Read(_configuration).Settings is not { } settings)
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.ServiceUnavailable, "plugin.notConfigured");
        }

        var sites = new SitesApi(_httpClients, settings.SitesApi);
        var ai = new AiSitesApi(_httpClients, settings.AiApi);
        var siteRoutes = new SiteRoutes(settings, sites, ai, _logger, _time);
        var adminRoutes = new AdminRoutes(settings, sites, ai, siteRoutes, _logger);
        try
        {
            switch (call.RouteId)
            {
                case RouteIds.DashboardCredits:
                    return await adminRoutes.DashboardAsync(call, ct);
                case RouteIds.AdminOverview:
                    return adminRoutes.Overview(call, (await GetStatusAsync(call.Language, ct)).Message);
            }

            var (route, problem) = await RouteContext.ReadAsync(call, settings, _logger, ct);
            if (route is null)
            {
                return problem!;
            }

            var chatRoutes = new ChatRoutes(settings, ai, siteRoutes, _logger);
            return call.RouteId switch
            {
                RouteIds.SiteGet => await siteRoutes.GetAsync(route, ct),
                RouteIds.SiteCreate => await siteRoutes.CreateAsync(route, ct),
                RouteIds.SiteVersions => await siteRoutes.VersionsAsync(route, ct),
                RouteIds.SitePublish => await siteRoutes.PublishAsync(route, ct),
                RouteIds.SiteCredits => await siteRoutes.CreditsAsync(route, ct),
                RouteIds.ChatSend => await chatRoutes.SendAsync(route, ct),
                RouteIds.ChatHistory => await chatRoutes.HistoryAsync(route, ct),
                RouteIds.ChatReset => await chatRoutes.ResetAsync(route, ct),
                RouteIds.AdminService => await adminRoutes.ServiceAsync(route, ct),
                _ => RouteContext.Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"),
            };
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Route {RouteId} failed upstream: {Failure}", call.RouteId, ex.Message);
            return RouteContext.Problem(call.Language, HttpStatusCode.BadGateway, "site.unavailable");
        }
    }

    /// <summary>
    /// Settings first, then one call to each service with its key: <see cref="PluginStatusLevel.Ok"/> when both answer,
    /// <see cref="PluginStatusLevel.Error"/> for a bad setting or a refused key,
    /// <see cref="PluginStatusLevel.Warning"/> for a service that is down or slow.
    /// </summary>
    /// <param name="language">The admin's language.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status line.</returns>
    public async Task<PluginStatusReport> GetStatusAsync(string language, CancellationToken ct)
    {
        var read = PluginSettings.Read(_configuration);
        if (read.Settings is not { } settings)
        {
            return new PluginStatusReport(PluginStatusLevel.Error, Texts.Get("status.settings", language, read.InvalidField!));
        }

        return await ProbeAsync(SitesApi.ClientName, () => new SitesApi(_httpClients, settings.SitesApi).WhoAmIAsync(ct), language)
            ?? await ProbeAsync(
                AiSitesApi.ClientName,
                () => new AiSitesApi(_httpClients, settings.AiApi).GetCreditsAsync($"{settings.OwnerPrefix}:status", ct),
                language)
            ?? new PluginStatusReport(PluginStatusLevel.Ok, Texts.Get("status.connected", language));
    }

    /// <summary>The settings, or a throw naming the field at fault: a hook must never pass as done unconfigured.</summary>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or invalid.</exception>
    private PluginSettings Settings()
    {
        var read = PluginSettings.Read(_configuration);
        return read.Settings ?? throw new InvalidOperationException(Texts.Get("status.settings", null, read.InvalidField!));
    }

    /// <summary>The AI credits side of the fulfilment hooks.</summary>
    /// <returns>The credits fulfilment.</returns>
    private CreditFulfilment Credits()
    {
        var settings = Settings();
        return new CreditFulfilment(settings, new AiSitesApi(_httpClients, settings.AiApi), _logger);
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
            _logger.LogWarning("Status check of {Service} failed: {Failure}", service, ex.Message);
            return ex switch
            {
                { Status: 401 or 403 } => new PluginStatusReport(PluginStatusLevel.Error, Texts.Get("status.refused", language, service)),
                { IsTimeout: true } or { Status: 0 } => new PluginStatusReport(PluginStatusLevel.Warning, Texts.Get("status.unreachable", language, service)),
                _ => new PluginStatusReport(PluginStatusLevel.Warning, Texts.Get("status.failed", language, service)),
            };
        }
    }
}
