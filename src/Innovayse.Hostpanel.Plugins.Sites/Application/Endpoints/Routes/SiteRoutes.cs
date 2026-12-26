using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The site routes of a live hosting service: they read the site and its versions, and publish. Creating the
/// site is <see cref="SiteCreation"/>.
/// </summary>
internal sealed class SiteRoutes
{
    /// <summary>The query parameter a preview address names its live release in.</summary>
    public const string ReleaseQuery = "release";

    /// <summary>
    /// The steps of a creation once its site exists: the live target, the websites, the live environment and the preview
    /// environment, one after each unfinished <see cref="SiteState"/>.
    /// </summary>
    private const int SetupSteps = 4;

    /// <summary>The version statuses of the site service, each with its sentence.</summary>
    private static readonly Dictionary<string, string> VersionStatusKeys = new(StringComparer.Ordinal)
    {
        ["Draft"] = "versions.state.draft",
        ["Checking"] = "versions.state.checking",
        ["Checked"] = "versions.state.checked",
        ["Failed"] = "versions.state.failed",
        ["Building"] = "versions.state.building",
        ["Built"] = "versions.state.built",
    };

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SiteRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="logger">Logger.</param>
    public SiteRoutes(PluginSettings settings, ISitesApi sites, ILogger logger)
    {
        _settings = settings;
        _sites = sites;
        _logger = logger;
    }

    /// <summary>
    /// How far the service's creation got, when it has made its site and waits, at whatever step it stopped, for the next create
    /// call to finish it.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, or null when no creation is pending.</returns>
    internal async Task<SiteState?> PendingSetupAsync(RouteContext route, CancellationToken ct) =>
        await route.Links.SiteAsync(route.ServiceId, ct) is { State: not SiteState.Ready } begun && begun.SiteId != Guid.Empty ? begun.State : null;

    /// <summary>A service whose creation was begun and waits for the next create call to finish it.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="state">How far the creation got.</param>
    /// <returns>The view.</returns>
    private NoSiteView Pending(RouteContext route, SiteState state) =>
        new(
            false,
            SiteStatuses.SettingUp,
            Texts.Get(TextKeys.SiteSettingUp, route.Language),
            _settings.Nameservers.ToViews(),
            true,
            Texts.Get(TextKeys.CreateFinishStep, route.Language, SetupStep(state), SetupSteps));

    /// <summary>
    /// The answer of a create call that stopped at a step boundary: the site as it reads while being set up, and the step the
    /// next call does. The page sends that call by itself (<c>repeatUntil</c> in <c>views/builder.json</c>) and shows the
    /// sentence as the progress.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="state">How far the creation got.</param>
    /// <returns>The reply.</returns>
    internal PluginReply Progress(RouteContext route, SiteState state) =>
        RouteContext.Ok(Pending(route, state) with { Message = Texts.Get(TextKeys.CreateProgress, route.Language, SetupStep(state), SetupSteps) });

    /// <summary>The step of the setup the next create call starts with, counted from 1.</summary>
    /// <param name="state">How far the creation got.</param>
    /// <returns>The step.</returns>
    private static int SetupStep(SiteState state) => state switch
    {
        SiteState.Targeted => 2,
        SiteState.WebsitesReady => 3,
        SiteState.LivePrepared => SetupSteps,
        _ => 1,
    };

    /// <summary>The site of the service, as the client sees it: no host, user, key, site id or owner.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site, or <c>hasSite: false</c>.</returns>
    public Task<PluginReply> GetAsync(RouteContext route, CancellationToken ct) => ReadAsync(route, ct, null);

    /// <summary>
    /// A read the AI site tab makes on a service of the caller that holds no AI site, such as the hosting account a site's
    /// stage is deployed to: the site status is a note that names where the site is built,
    /// the builder's top line reads as no site with no builder to open (#71), and any other read keeps
    /// <paramref name="otherwise"/>.
    /// </summary>
    /// <param name="call">The call, a client read whose service the plugin builds no site on.</param>
    /// <param name="otherwise">The reply for a route without a neutral answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    public Task<PluginReply> OutsideAsync(PluginCall call, PluginReply otherwise, CancellationToken ct) => Task.FromResult(Outside(call, otherwise));

    /// <summary>The neutral answer of <see cref="OutsideAsync"/>.</summary>
    /// <param name="call">The call.</param>
    /// <param name="otherwise">The reply for a route without a neutral answer.</param>
    /// <returns>The reply.</returns>
    private PluginReply Outside(PluginCall call, PluginReply otherwise)
    {
        switch (call.Route)
        {
            case RouteTemplates.Site:
                return RouteContext.Ok(new NoSiteView(
                    false, SiteStatuses.Elsewhere, Texts.Get(TextKeys.SiteElsewhere, call.Language), _settings.Nameservers.ToViews(), false));
            case RouteTemplates.SiteState:
                var none = Texts.Get(TextKeys.StateNone, call.Language);
                return RouteContext.Ok(new BuilderStateView(
                    none,
                    false,
                    false,
                    SiteStatuses.PublishNone,
                    null,
                    null,
                    null,
                    none,
                    null,
                    new Dictionary<string, string>(StringComparer.Ordinal),
                    SiteStatuses.PublishNone,
                    null));
            default:
                return otherwise;
        }
    }

    /// <summary>The site of the service, with the sentence a form shows after it changed the site.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="message">The sentence, or null for a plain read.</param>
    /// <returns>The site, or <c>hasSite: false</c>.</returns>
    internal async Task<PluginReply> ReadAsync(RouteContext route, CancellationToken ct, string? message)
    {
        var nameservers = _settings.Nameservers.ToViews();
        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (site is null)
        {
            return await PendingSetupAsync(route, ct) is { } state
                ? RouteContext.Ok(Pending(route, state))
                : RouteContext.Ok(new NoSiteView(false, SiteStatuses.None, Texts.Get("site.state.none", route.Language), nameservers, false));
        }

        return RouteContext.Ok(site.ToView(StatusText(site.Status, route.Language), Url(site.Prod, site.LiveProdRelease), nameservers, message));
    }

    /// <summary>The site's status in the reader's language; a status the plugin has no words for is shown as it is.</summary>
    /// <param name="status">The status the site service reports.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The status shown.</returns>
    private static string StatusText(string status, string? language) => status switch
    {
        SiteStatuses.Active => Texts.Get("site.state.active", language),
        _ => status,
    };

    /// <summary>A page of the site's versions: number, message, status and creation time only.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The versions, or an empty list without a site.</returns>
    public async Task<PluginReply> VersionsAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? RouteContext.Ok(Array.Empty<VersionView>());
        }

        var page = route.Call.Query.TryGetValue("page", out var raw) && raw.Count == 1 && int.TryParse(raw[0], out var number) && number is > 0 and < 10_000 ? number : 1;
        var versions = await _sites.ListVersionsAsync(site.Id, page, 20, ct);
        return RouteContext.Ok(versions.Items.Select(version => version.ToView(Placement(site, version, route.Language), VersionChecks.Summary(version, route.Language))).ToList());
    }

    /// <summary>
    /// What the client sees as a version's status: where it runs once it was deployed (live, or on the preview), its check and build
    /// status otherwise. The site service keeps a version "Built" after a deploy; where it runs is the site's live releases.
    /// </summary>
    /// <param name="site">The site.</param>
    /// <param name="version">The version.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The status shown.</returns>
    private static string Placement(SiteInfo site, VersionInfo version, string? language) => version.ReleaseId switch
    {
        null => VersionStatusText(version.Status, language),
        var release when release == site.LiveProdRelease => Texts.Get("versions.live", language),
        var release when release == site.LivePreviewRelease => Texts.Get("versions.onPreview", language),
        _ => VersionStatusText(version.Status, language),
    };

    /// <summary>A version's check and build status in the reader's language; one the plugin has no words for is shown as it is.</summary>
    /// <param name="status">The status the site service reports.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The status shown.</returns>
    internal static string VersionStatusText(string status, string? language) =>
        VersionStatusKeys.TryGetValue(status, out var key) ? Texts.Get(key, language) : status;

    /// <summary>Removes a version the owner no longer needs, after the form's confirmation; one that is still used is refused.</summary>
    /// <param name="route">The route context; the body names the version under <c>number</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmation, or why the version stays.</returns>
    public async Task<PluginReply> RemoveVersionAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        if (route.VersionNumber() is not { } number)
        {
            return route.Problem(HttpStatusCode.BadRequest, "versions.removeNumber");
        }

        try
        {
            await _sites.RemoveVersionAsync(site.Id, number, ct);
        }
        catch (UpstreamException ex) when (ex.Code is UpstreamCodes.VersionInUse or UpstreamCodes.VersionNotFound || ex.Status == (int)HttpStatusCode.Conflict)
        {
            return ex.Code == UpstreamCodes.VersionNotFound
                ? route.Problem(HttpStatusCode.NotFound, "versions.removeNotFound")
                : route.Problem(HttpStatusCode.Conflict, "versions.removeInUse");
        }

        return RouteContext.Ok(new { message = Texts.Get("versions.removed", route.Language) });
    }

    /// <summary>
    /// Puts an earlier version, whichever it is, on the preview, so the owner can look at it and publish it. The live site never
    /// changes: restoring is a preview deployment, and the publish that follows is the owner's own confirmed step.
    /// </summary>
    /// <param name="route">The route context; the body names the version under <c>number</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The confirmation, or why the version cannot be put on the preview.</returns>
    public async Task<PluginReply> RestoreVersionAsync(RouteContext route, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteSuspended);
        }

        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        if (route.VersionNumber() is not { } number)
        {
            return route.Problem(HttpStatusCode.BadRequest, TextKeys.RestoreNumber);
        }

        try
        {
            await _sites.DeployPreviewAsync(site.Id, number, ct);
        }
        catch (UpstreamException ex) when (ex.Status is (int)HttpStatusCode.NotFound or (int)HttpStatusCode.Conflict)
        {
            return ex switch
            {
                { Code: UpstreamCodes.VersionNotFound } or { Status: (int)HttpStatusCode.NotFound } =>
                    route.Problem(HttpStatusCode.NotFound, "versions.removeNotFound"),
                { Code: UpstreamCodes.DeploymentInProgress } => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                { Code: UpstreamCodes.PreviewNotConfigured } => route.Problem(HttpStatusCode.Conflict, TextKeys.PreviewNotReady),
                _ => route.Problem(HttpStatusCode.Conflict, TextKeys.RestoreNotReady),
            };
        }

        _logger.LogInformation("Version {Number} of the site of service {ServiceId} is going back on the preview.", number, route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.RestoreStarted, route.Language, number)));
    }

    /// <summary>Publishes the version on the preview to the live site, once the owner confirmed it.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> PublishAsync(RouteContext route, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, "site.suspended");
        }

        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        // A call that names no version has seen none; publishing whatever is on the preview now could ship a version never shown.
        if (route.ExpectedVersion() is not { } expected)
        {
            return route.Problem(HttpStatusCode.Conflict, "publish.stale");
        }

        if (site.LivePreviewRelease is null)
        {
            return route.Problem(HttpStatusCode.Conflict, "publish.nothingOnPreview");
        }

        try
        {
            // The number goes into the service's own publish check rather than being compared here: that check refuses a
            // version no longer live on the preview and publishes this number or nothing, so no moment is left between the two.
            await _sites.PublishAsync(site.Id, expected, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict || ex.Code == UpstreamCodes.VersionNotFound)
        {
            return ex.Code switch
            {
                UpstreamCodes.DeploymentInProgress => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                UpstreamCodes.PublishRuleRequired => route.Problem(HttpStatusCode.Conflict, "publish.needsApproval"),
                UpstreamCodes.PublishPreviewNotVerified or UpstreamCodes.VersionNotFound => route.Problem(HttpStatusCode.Conflict, "publish.stale"),
                _ => route.Problem(HttpStatusCode.Conflict, "publish.notReady"),
            };
        }

        _logger.LogInformation("Version {Number} of the site of service {ServiceId} is being published.", expected, route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get("publish.started", route.Language, expected)));
    }

    /// <summary>
    /// Deploys the version that is live again: the same release, a fresh deploy job, so a change to the platform's deploy layer
    /// reaches a live site without a new version. Kit and application sites alike; the rollback target stays where it was.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or a problem.</returns>
    public async Task<PluginReply> RedeployAsync(RouteContext route, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, "site.suspended");
        }

        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        // Only the version the button showed as live, and only while it still is: this route never puts another version live.
        var live = site.LiveProdRelease is null ? null : await _sites.FindVersionByReleaseAsync(site.Id, site.LiveProdRelease, ct);
        if (route.ExpectedVersion() is not { } expected || live is null || live.Number != expected)
        {
            return route.Problem(HttpStatusCode.Conflict, "redeploy.stale");
        }

        try
        {
            await _sites.PublishAsync(site.Id, expected, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict || ex.Code == UpstreamCodes.VersionNotFound)
        {
            return ex.Code switch
            {
                UpstreamCodes.DeploymentInProgress => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                UpstreamCodes.PublishPreviewNotVerified or UpstreamCodes.VersionNotFound => route.Problem(HttpStatusCode.Conflict, "redeploy.stale"),
                _ => route.Problem(HttpStatusCode.Conflict, "publish.notReady"),
            };
        }

        // The audit line of the client's action; the site service records the deployment with its redeploy reason.
        _logger.LogInformation("Live version {Number} of the site of service {ServiceId} is being redeployed.", expected, route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get("redeploy.started", route.Language, expected)));
    }


    /// <summary>
    /// The upstream site of the service, checked against the caller's owner: a record that names another owner's site
    /// (a corrupted store) answers not found.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site, null without one, or a problem.</returns>
    internal async Task<SiteLookup> SiteAsync(RouteContext route, CancellationToken ct)
    {
        if (await route.Links.SiteAsync(route.ServiceId, ct) is not { State: SiteState.Ready } record)
        {
            return SiteLookup.None;
        }

        SiteInfo site;
        try
        {
            site = await _sites.GetSiteAsync(record.SiteId, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return SiteLookup.Refused(route.Problem(HttpStatusCode.NotFound, "site.notFound"));
        }

        return site.OwnerRef == route.Owner
            ? SiteLookup.Found(site)
            : SiteLookup.Refused(route.Problem(HttpStatusCode.NotFound, "site.notFound"));
    }

    /// <summary>
    /// The address of the live site: plain http on a reserved test, local or localhost domain, https otherwise. It names the
    /// release live as <c>?release=</c>, so a new publish is a new address: the builder's preview frame loads it afresh
    /// instead of showing the page the browser cached for the same address before. With no release live there is no address:
    /// the domain then serves the hosting server's own default page, which is not the client's site.
    /// </summary>
    /// <param name="target">The hosting account.</param>
    /// <param name="release">The release live on the live site, or null.</param>
    /// <returns>The address, or null.</returns>
    internal string? Url(TargetInfo? target, string? release)
    {
        if (target is null || string.IsNullOrEmpty(release))
        {
            return null;
        }

        var port = _settings.PreviewPort is { } number ? $":{number.ToString(CultureInfo.InvariantCulture)}" : string.Empty;
        return $"{SchemeOf(target.Domain)}://{target.Domain}{port}/?{ReleaseQuery}={Uri.EscapeDataString(release)}";
    }

    /// <summary>The scheme a domain is served on: plain http on a reserved test, local or localhost domain, https otherwise.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns><c>http</c> or <c>https</c>.</returns>
    internal static string SchemeOf(string domain) =>
        domain.EndsWith(".test", StringComparison.OrdinalIgnoreCase) || domain.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
        || domain.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            ? Uri.UriSchemeHttp
            : Uri.UriSchemeHttps;
}
