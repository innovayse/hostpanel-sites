using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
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

/// <summary>The routes only the builder page reads: its top line and the undo of a change.</summary>
internal sealed class BuilderRoutes
{
    /// <summary>
    /// The client portal path of a service's builder page; <c>{0}</c> is the service. The portal serves a plugin's pages
    /// at <c>/apps/&lt;plugin&gt;/&lt;path&gt;</c>, with no <c>/client</c> segment.
    /// </summary>
    private const string BuilderPathFormat = "/apps/innovayse-sites/services/{0}/builder";

    /// <summary>What separates the parts of the top line.</summary>
    private const string Separator = " · ";

    /// <summary>The name the site service gives a deployment still under way.</summary>
    private const string DeploymentRunning = "Running";

    /// <summary>The names the site service gives a deployment that put its release live.</summary>
    private const string DeploymentSucceeded = "Succeeded";

    /// <summary>The id of the preview block's live source in <c>views/builder.json</c>.</summary>
    private const string PreviewSourceLive = "live";

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>The AI service.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="BuilderRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="ai">The AI service.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    /// <param name="logger">Logger.</param>
    public BuilderRoutes(PluginSettings settings, ISitesApi sites, IAiSitesApi ai, SiteRoutes siteRoutes, ILogger logger)
    {
        _settings = settings;
        _sites = sites;
        _ai = ai;
        _siteRoutes = siteRoutes;
        _logger = logger;
    }

    /// <summary>The top line of the builder; every value is read from the services, none is remembered.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, or a problem.</returns>
    public async Task<PluginReply> StateAsync(RouteContext route, CancellationToken ct)
    {
        var path = string.Format(CultureInfo.InvariantCulture, BuilderPathFormat, route.ServiceId);
        var order = _settings.OrderUrl?.ToString();
        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null)
        {
            return problem;
        }

        var credits = await CreditsTextAsync(route, ct);
        if (site is null)
        {
            var none = Join(Texts.Get(TextKeys.StateNone, route.Language), credits);
            return RouteContext.Ok(new BuilderStateView(
                none,
                false,
                false,
                SiteStatuses.PublishNone,
                path,
                order,
                null,
                null,
                Texts.Get(TextKeys.StateNone, route.Language),
                credits,
                null,
                new Dictionary<string, string>(StringComparer.Ordinal),
                SiteStatuses.PublishNone,
                null));
        }

        // By release, never from a page of versions: a site past the newest page would show nothing live and offer no publish.
        var live = await VersionOfAsync(site.Id, site.LiveProdRelease, ct);
        var onPreview = site.LivePreviewRelease == site.LiveProdRelease ? live : await VersionOfAsync(site.Id, site.LivePreviewRelease, ct);
        var canPublish = onPreview is not null && onPreview.ReleaseId != site.LiveProdRelease;
        var canPreview = onPreview is not null && !string.IsNullOrEmpty(site.Prod?.PreviewDomain);
        var latest = await _sites.LatestDeploymentAsync(site.Id, SiteEnvironment.Prod, ct);
        var liveText = live is null ? Texts.Get(TextKeys.StateNoLive, route.Language) : Texts.Get(TextKeys.StateLive, route.Language, live.Number);
        var headline = Join(
            site.DisplayName,
            site.Prod?.Domain,
            liveText,
            canPublish ? Texts.Get(TextKeys.StateReady, route.Language, onPreview!.Number) : null,
            credits);
        return RouteContext.Ok(new BuilderStateView(
            headline,
            canPublish,
            canPreview,
            PublishState(latest),
            path,
            order,
            site.DisplayName,
            site.Prod?.Domain,
            liveText,
            credits,
            canPublish ? Texts.Get(TextKeys.StatePublish, route.Language, onPreview!.Number) : null,
            LiveNotes(live, route.Language),
            PublishState(await _sites.LatestDeploymentAsync(site.Id, SiteEnvironment.Preview, ct)),
            canPublish ? onPreview!.Number : null,
            onPreview?.Number,
            onPreview is null ? null : site.LivePreviewRelease,
            live is not null,
            live is null ? null : Texts.Get(TextKeys.StateRedeploy, route.Language, live.Number),
            live?.Number));
    }

    /// <summary>Puts the previous version back on the preview; the live site is not touched.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or a problem.</returns>
    public async Task<PluginReply> UndoAsync(RouteContext route, CancellationToken ct)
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

        // A call that names no version has seen none; undoing whatever is on the preview now could undo a change never shown.
        if (route.ExpectedVersion() is not { } expected)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.UndoStale);
        }

        try
        {
            await _sites.RollbackPreviewAsync(site.Id, expected, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
        {
            return ex.Code switch
            {
                UpstreamCodes.DeploymentInProgress => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                UpstreamCodes.RollbackVersionMoved => route.Problem(HttpStatusCode.Conflict, TextKeys.UndoStale),
                _ => route.Problem(HttpStatusCode.Conflict, TextKeys.UndoNothing),
            };
        }

        _logger.LogInformation("The preview of the site of service {ServiceId} is going back a version.", route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.UndoStarted, route.Language)));
    }

    /// <summary>The sentence over the live site's frame; a site with no version live has none.</summary>
    /// <param name="live">The version live, or null.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The sentences by source id.</returns>
    private static Dictionary<string, string> LiveNotes(VersionInfo? live, string? language)
    {
        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        if (live is not null)
        {
            notes[PreviewSourceLive] = Texts.Get(TextKeys.NoteLive, language, live.Number);
        }

        return notes;
    }

    /// <summary>The state of a publish as the page's follow-up reads it.</summary>
    /// <param name="latest">The newest deployment to prod, or null.</param>
    /// <returns>The state.</returns>
    private static string PublishState(DeploymentInfo? latest) => latest?.Status switch
    {
        null => SiteStatuses.PublishNone,
        DeploymentRunning => SiteStatuses.PublishRunning,
        DeploymentSucceeded => SiteStatuses.PublishDone,
        _ => SiteStatuses.PublishFailed,
    };

    /// <summary>The version behind a release.</summary>
    /// <param name="siteId">The site.</param>
    /// <param name="releaseId">The release, or null when nothing is live there.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The version, or null.</returns>
    private async Task<VersionInfo?> VersionOfAsync(Guid siteId, string? releaseId, CancellationToken ct) =>
        releaseId is null ? null : await _sites.FindVersionByReleaseAsync(siteId, releaseId, ct);

    /// <summary>The credits part of the top line; left out when the AI does not answer, so the rest of the line still shows.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sentence, or null.</returns>
    private async Task<string?> CreditsTextAsync(RouteContext route, CancellationToken ct)
    {
        try
        {
            var credits = await _ai.GetCreditsAsync(route.Owner, ct);
            return Texts.Get(TextKeys.StateCredits, route.Language, credits.WholeAvailable().ToString("0", CultureInfo.InvariantCulture));
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The credits of service {ServiceId} could not be read: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            return null;
        }
    }

    /// <summary>Joins the parts of the top line that have a value.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The line.</returns>
    private static string Join(params string?[] parts) => string.Join(Separator, parts.Where(part => !string.IsNullOrEmpty(part)));
}
