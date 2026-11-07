using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The routes only the builder page reads: its top line and the undo of a change.</summary>
internal sealed class BuilderRoutes
{
    /// <summary>The panel path of a service's builder page; <c>{0}</c> is the service.</summary>
    private const string BuilderPathFormat = "/client/apps/innovayse-sites/services/{0}/builder";

    /// <summary>What separates the parts of the top line.</summary>
    private const string Separator = " · ";

    /// <summary>The name innovayse-sites gives a deployment still under way.</summary>
    private const string DeploymentRunning = "Running";

    /// <summary>The names innovayse-sites gives a deployment that put its release live.</summary>
    private const string DeploymentSucceeded = "Succeeded";

    /// <summary>The id of the preview block's stage source in <c>views/builder.json</c>.</summary>
    private const string PreviewSourceStage = "preview";

    /// <summary>The id of the preview block's live source in <c>views/builder.json</c>.</summary>
    private const string PreviewSourceLive = "live";

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-sites.</summary>
    private readonly ISitesApi _sites;

    /// <summary>innovayse-ai.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="BuilderRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">innovayse-sites.</param>
    /// <param name="ai">innovayse-ai.</param>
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
        var stage = site.LiveStageRelease == site.LiveProdRelease ? live : await VersionOfAsync(site.Id, site.LiveStageRelease, ct);
        var canPublish = stage is not null && stage.ReleaseId != site.LiveProdRelease;
        var latest = await _sites.LatestDeploymentAsync(site.Id, SiteTarget.Prod, ct);
        var liveText = live is null ? Texts.Get(TextKeys.StateNoLive, route.Language) : Texts.Get(TextKeys.StateLive, route.Language, live.Number);
        var headline = Join(
            site.DisplayName,
            site.Prod?.Domain,
            liveText,
            canPublish ? Texts.Get(TextKeys.StateReady, route.Language, stage!.Number) : null,
            credits);
        return RouteContext.Ok(new BuilderStateView(
            headline,
            canPublish,
            PublishState(latest),
            path,
            order,
            site.DisplayName,
            site.Prod?.Domain,
            liveText,
            credits,
            canPublish ? Texts.Get(TextKeys.StatePublish, route.Language, stage!.Number) : null,
            PreviewNotes(stage, live, route.Language),
            PublishState(await _sites.LatestDeploymentAsync(site.Id, SiteTarget.Stage, ct)),
            canPublish ? stage!.Number : null,
            // The release the selection check compares with (site.LiveStageRelease), never the version's own ReleaseId: a version
            // deployed again carries a newer release than the one a deploy or an undo left live, and the two would differ.
            stage is null ? null : site.LiveStageRelease,
            stage?.Number));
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
            await _sites.RollbackStageAsync(site.Id, expected, ct);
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

    /// <summary>The sentence over each preview source; a source with no version on it has none.</summary>
    /// <param name="stage">The version on the preview, or null.</param>
    /// <param name="live">The version live, or null.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The sentences by source id.</returns>
    private static Dictionary<string, string> PreviewNotes(VersionInfo? stage, VersionInfo? live, string? language)
    {
        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        if (stage is not null)
        {
            notes[PreviewSourceStage] = Texts.Get(stage.Number == live?.Number ? TextKeys.NoteStageLive : TextKeys.NoteStagePending, language, stage.Number);
        }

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
            _logger.LogWarning("The credits of service {ServiceId} could not be read: {Code} {Status}", route.ServiceId, ex.Code, ex.Status);
            return null;
        }
    }

    /// <summary>Joins the parts of the top line that have a value.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The line.</returns>
    private static string Join(params string?[] parts) => string.Join(Separator, parts.Where(part => !string.IsNullOrEmpty(part)));
}
