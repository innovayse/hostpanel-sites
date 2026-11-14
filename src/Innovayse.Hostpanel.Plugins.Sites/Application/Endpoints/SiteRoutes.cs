using System.Globalization;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The site routes of a live hosting service. Creating binds the service and a free stage account to a new
/// innovayse-sites site and gives it a deploy key on each account (issued by the host, handed straight to
/// innovayse-sites, kept nowhere); the other routes read the site, its versions and credits, and publish.
/// </summary>
internal sealed partial class SiteRoutes
{
    /// <summary>The longest site name.</summary>
    public const int MaxNameLength = 60;

    /// <summary>The query parameter a preview address names its live release in.</summary>
    public const string ReleaseQuery = "release";

    /// <summary>The label the host shows next to a deploy key.</summary>
    public const string KeyLabel = "AI site deploy";

    /// <summary>How long revoking a key after a failed binding may take.</summary>
    public static readonly TimeSpan RevokeTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The version statuses of innovayse-sites, each with its sentence.</summary>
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

    /// <summary>innovayse-sites.</summary>
    private readonly ISitesApi _sites;

    /// <summary>innovayse-ai.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SiteRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="sites">innovayse-sites.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">The clock.</param>
    public SiteRoutes(PluginSettings settings, ISitesApi sites, IAiSitesApi ai, ILogger logger, TimeProvider time)
    {
        _settings = settings;
        _sites = sites;
        _ai = ai;
        _logger = logger;
        _time = time;
    }

    /// <summary>
    /// Creates the site of the service, resumably and in two calls, each binding one target: the first creates the site (or
    /// takes up an existing site of the owner with the slug) and sets its stage target, answering 202 with
    /// <c>setupPending: true</c>; the next sets the live target and answers the site. A key issue goes to the hosting
    /// server's SSH agent, which can be slow, so one call never waits for two of them inside the host's time limit. Each
    /// issued key is recorded before it is used and revoked when its binding fails, so no key is left unknown.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site, as <see cref="GetAsync"/> shows it, the pending setup, or a problem.</returns>
    public async Task<PluginReply> CreateAsync(RouteContext route, CancellationToken ct)
    {
        var record = await route.Links.SiteAsync(route.ServiceId, ct);
        if (record is { State: SiteState.Ready })
        {
            return route.Problem(HttpStatusCode.Conflict, "create.exists");
        }

        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, "site.suspended");
        }

        try
        {
            if (record is { State: SiteState.StageBound } bound)
            {
                // The second call: the site and its stage target exist, the name and slug were taken by the first one.
                var key = await BindAsync(
                    route, bound.SiteId, SiteTarget.Prod, route.ServiceId, bound.ProdKeyId, issued => bound = bound with { ProdKeyId = issued }, () => bound, ct);
                bound = bound with { ProdKeyId = key, State = SiteState.Ready };
                await route.Links.SaveSiteAsync(route.ServiceId, bound, ct);
                _logger.LogInformation("The site of service {ServiceId} is ready.", route.ServiceId);
                return await ReadAsync(route, ct, Texts.Get("create.done", route.Language));
            }

            return await CreateWithStageAsync(route, record, ct);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Creating the site of service {ServiceId} stopped upstream: {Code} {Status}", route.ServiceId, ex.Code, ex.Status);
            return ex.Code switch
            {
                UpstreamCodes.SiteSlugExists => route.Problem(HttpStatusCode.Conflict, "create.slugTaken"),
                UpstreamCodes.HostingTargetShared => route.Problem(HttpStatusCode.Conflict, "create.targetShared"),
                _ => route.Problem(HttpStatusCode.BadGateway, "site.unavailable"),
            };
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("The host refused SSH access for service {ServiceId}: {Failure}", route.ServiceId, ex.Failure);

            // One sentence per reason the host gives, so the client knows whether to wait, retry or ask support. A
            // failure the host may add later still answers a sentence, never a fault.
            return ex.Failure switch
            {
                PluginHostAccessFailure.NotAllowed => route.Problem(HttpStatusCode.Conflict, "create.sshNotAllowed"),
                PluginHostAccessFailure.NotFound => route.Problem(HttpStatusCode.NotFound, "create.sshNotFound"),
                PluginHostAccessFailure.Unavailable => route.Problem(HttpStatusCode.Conflict, "create.sshUnavailable"),
                PluginHostAccessFailure.LimitReached => route.Problem(HttpStatusCode.Conflict, "create.sshLimitReached"),
                PluginHostAccessFailure.ServerUnavailable => route.Problem(HttpStatusCode.ServiceUnavailable, "create.sshServerUnavailable"),
                _ => route.Problem(HttpStatusCode.Conflict, "create.noSsh"),
            };
        }
    }

    /// <summary>
    /// The first create call: checks the name and slug, takes a free stage account, creates the site unless the record
    /// already names one, and sets the stage target. Each step is skipped when the record says it is done.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="record">The record of an earlier attempt, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>202 with the pending setup, or a problem.</returns>
    private async Task<PluginReply> CreateWithStageAsync(RouteContext route, SiteRecord? record, CancellationToken ct)
    {
        if (route.Body() is not { } body)
        {
            return route.Problem(HttpStatusCode.BadRequest, "create.badBody");
        }

        var name = Text(body, "name")?.Trim();
        var slug = Text(body, "slug")?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
        {
            return route.Problem(HttpStatusCode.BadRequest, "create.badName", MaxNameLength);
        }

        if (slug is null || !SlugPattern().IsMatch(slug))
        {
            return route.Problem(HttpStatusCode.BadRequest, "create.badSlug");
        }

        var stage = record is null
            ? await route.Services.FreeStageAsync(route.Links, ct)
            : route.Services.Stages.FirstOrDefault(candidate => candidate.Id == record.StageServiceId && candidate.Status == PluginServiceStatus.Active);
        if (stage is null)
        {
            return route.Problem(HttpStatusCode.Conflict, "create.noStage", _settings.OrderUrl?.ToString() ?? string.Empty);
        }

        await route.Links.ClaimStageAsync(stage.Id, route.ServiceId, ct);
        var current = record ?? new SiteRecord(Guid.Empty, stage.Id, null, null, SiteState.Creating, _time.GetUtcNow());
        await route.Links.SaveSiteAsync(route.ServiceId, current, ct);

        if (current.SiteId == Guid.Empty)
        {
            var existing = (await _sites.ListSitesAsync(route.Owner, ct)).FirstOrDefault(site => site.Slug == slug);
            var site = existing ?? await _sites.CreateSiteAsync(slug, name, route.Owner, ct);
            current = current with { SiteId = site.Id };
            await route.Links.SaveSiteAsync(route.ServiceId, current, ct);
        }

        var key = await BindAsync(
            route, current.SiteId, SiteTarget.Stage, stage.Id, current.StageKeyId, issued => current = current with { StageKeyId = issued }, () => current, ct);
        current = current with { StageKeyId = key, State = SiteState.StageBound };
        await route.Links.SaveSiteAsync(route.ServiceId, current, ct);
        _logger.LogInformation("The stage target of the site of service {ServiceId} is set; the live target is next.", route.ServiceId);
        return PluginReply.Json(Pending(route, Texts.Get("create.stageReady", route.Language)), (int)HttpStatusCode.Accepted);
    }

    /// <summary>A service whose site has its stage target and waits for the next create call to set the live one.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="message">The sentence a form shows, or null for a plain read.</param>
    /// <returns>The view.</returns>
    private NoSiteView Pending(RouteContext route, string? message) =>
        new(false, SiteStatuses.SettingUp, Texts.Get("site.state.settingUp", route.Language), _settings.Nameservers.ToViews(), true, message);

    /// <summary>The site of the service, as the client sees it: no host, user, key, site id or owner.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site, or <c>hasSite: false</c>.</returns>
    public Task<PluginReply> GetAsync(RouteContext route, CancellationToken ct) => ReadAsync(route, ct, null);

    /// <summary>The site of the service, with the sentence a form shows after it changed the site.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="message">The sentence, or null for a plain read.</param>
    /// <returns>The site, or <c>hasSite: false</c>.</returns>
    private async Task<PluginReply> ReadAsync(RouteContext route, CancellationToken ct, string? message)
    {
        var nameservers = _settings.Nameservers.ToViews();
        var (site, problem) = await SiteAsync(route, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (site is null)
        {
            return await route.Links.SiteAsync(route.ServiceId, ct) is { State: SiteState.StageBound }
                ? RouteContext.Ok(Pending(route, message))
                : RouteContext.Ok(new NoSiteView(false, SiteStatuses.None, Texts.Get("site.state.none", route.Language), nameservers, false));
        }

        return RouteContext.Ok(site.ToView(StatusText(site.Status, route.Language), Url(site.Stage, site.LiveStageRelease), Url(site.Prod, site.LiveProdRelease), nameservers, message));
    }

    /// <summary>The site's status in the reader's language; a status the plugin has no words for is shown as it is.</summary>
    /// <param name="status">The status innovayse-sites reports.</param>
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
    /// What the client sees as a version's status: where it runs once it was deployed (live, or on stage), its check and build
    /// status otherwise. innovayse-sites keeps a version "Built" after a deploy; where it runs is the site's live releases.
    /// </summary>
    /// <param name="site">The site.</param>
    /// <param name="version">The version.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The status shown.</returns>
    private static string Placement(SiteInfo site, VersionInfo version, string? language) => version.ReleaseId switch
    {
        null => VersionStatusText(version.Status, language),
        var release when release == site.LiveProdRelease => Texts.Get("versions.live", language),
        var release when release == site.LiveStageRelease => Texts.Get("versions.onStage", language),
        _ => VersionStatusText(version.Status, language),
    };

    /// <summary>A version's check and build status in the reader's language; one the plugin has no words for is shown as it is.</summary>
    /// <param name="status">The status innovayse-sites reports.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The status shown.</returns>
    internal static string VersionStatusText(string status, string? language) =>
        VersionStatusKeys.TryGetValue(status, out var key) ? Texts.Get(key, language) : status;

    /// <summary>Publishes the version live on stage to the live site.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or a problem.</returns>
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

        // A call that names no version has seen none; publishing whatever is on stage now could ship a version never shown.
        if (route.ExpectedVersion() is not { } expected)
        {
            return route.Problem(HttpStatusCode.Conflict, "publish.stale");
        }

        if (site.LiveStageRelease is null)
        {
            return route.Problem(HttpStatusCode.Conflict, "publish.nothingOnStage");
        }

        try
        {
            // The number goes into the service's own publish check rather than being compared here: that check refuses a
            // version no longer live on stage and publishes this number or nothing, so no moment is left between the two.
            await _sites.PublishAsync(site.Id, expected, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict || ex.Code == UpstreamCodes.VersionNotFound)
        {
            return ex.Code switch
            {
                UpstreamCodes.DeploymentInProgress => route.Problem(HttpStatusCode.Conflict, "publish.inProgress"),
                UpstreamCodes.PublishRuleRequired => route.Problem(HttpStatusCode.Conflict, "publish.needsApproval"),
                UpstreamCodes.PublishStageNotVerified or UpstreamCodes.VersionNotFound => route.Problem(HttpStatusCode.Conflict, "publish.stale"),
                _ => route.Problem(HttpStatusCode.Conflict, "publish.notReady"),
            };
        }

        _logger.LogInformation("Version {Number} of the site of service {ServiceId} is being published.", expected, route.ServiceId);
        return RouteContext.Ok(new MessageView(Texts.Get("publish.started", route.Language, expected)));
    }

    /// <summary>The caller's AI credits.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Available credits and whether the AI is paused.</returns>
    public async Task<PluginReply> CreditsAsync(RouteContext route, CancellationToken ct)
    {
        var credits = await _ai.GetCreditsAsync(route.Owner, ct);
        return RouteContext.Ok(credits.ToView());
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
    /// The address of a target's domain: plain http on a reserved test, local or localhost domain, https otherwise. With a
    /// release live on the target the address names it as <c>?release=</c>, so a new deploy is a new address: the builder's
    /// preview frame loads it afresh instead of showing the page the browser cached for the same address before.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="release">The release live on the target, or null.</param>
    /// <returns>The address, or null.</returns>
    internal string? Url(TargetInfo? target, string? release)
    {
        if (target is null)
        {
            return null;
        }

        var scheme = target.Domain.EndsWith(".test", StringComparison.OrdinalIgnoreCase) || target.Domain.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || target.Domain.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            ? "http"
            : "https";
        var port = _settings.PreviewPort is { } number ? $":{number.ToString(CultureInfo.InvariantCulture)}" : string.Empty;
        var query = string.IsNullOrEmpty(release) ? string.Empty : $"?{ReleaseQuery}={Uri.EscapeDataString(release)}";
        return $"{scheme}://{target.Domain}{port}/{query}";
    }

    /// <summary>A string property of the body.</summary>
    /// <param name="body">The body.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value, or null.</returns>
    private static string? Text(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>
    /// Gives a site target a deploy key: a key from an earlier attempt is revoked (its private half is gone), a new one
    /// is issued, recorded in the plugin store and handed to innovayse-sites, and revoked again when anything after the
    /// issue fails. Because it is recorded before it is used, a key whose revoke fails as well (a slow or gone SSH agent,
    /// a cancelled call) is still known, and the next attempt revokes it first.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="serviceId">The hosting service of the target.</param>
    /// <param name="previousKey">The key of an earlier attempt, or null.</param>
    /// <param name="remember">Puts the newly issued key into the caller's record.</param>
    /// <param name="record">The caller's record, with the key, as it is saved.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The key id.</returns>
    private async Task<Guid> BindAsync(
        RouteContext route, Guid siteId, SiteTarget target, int serviceId, Guid? previousKey, Action<Guid> remember, Func<SiteRecord> record, CancellationToken ct)
    {
        var host = route.Call.Host;
        if (previousKey is { } stale)
        {
            try
            {
                await host.RevokeSshAccessAsync(serviceId, stale, ct);
            }
            catch (PluginHostAccessException ex) when (ex.Failure == PluginHostAccessFailure.NotFound)
            {
                // Already revoked when the earlier attempt failed.
            }
        }

        var access = await host.IssueSshAccessAsync(serviceId, KeyLabel, ct);
        try
        {
            remember(access.KeyId);
            await route.Links.SaveSiteAsync(route.ServiceId, record(), ct);
            await _sites.SetTargetAsync(
                siteId, target, new TargetBody(access.Host, access.Port, access.Username, access.Domain ?? string.Empty, access.PrivateKey), ct);
            return access.KeyId;
        }
        catch (Exception failure)
        {
            await RevokeAfterFailureAsync(host, serviceId, access.KeyId);
            ExceptionDispatchInfo.Capture(failure).Throw();
            throw;
        }
    }

    /// <summary>
    /// Revokes a key issued for a binding that failed, so no key outlives its lost private half. The caller's token may
    /// already be cancelled, so the revoke has its own bounded one. A failed revoke is logged by key id and exception
    /// type and does not hide the binding's own failure, which the caller rethrows.
    /// </summary>
    /// <param name="host">The host API.</param>
    /// <param name="serviceId">The hosting service.</param>
    /// <param name="keyId">The key.</param>
    /// <returns>A task.</returns>
    private async Task RevokeAfterFailureAsync(IPluginHostApi host, int serviceId, Guid keyId)
    {
        using var revoke = new CancellationTokenSource(RevokeTimeout, _time);
        try
        {
            await host.RevokeSshAccessAsync(serviceId, keyId, revoke.Token);
        }
        catch (Exception ex) when (ex is PluginHostAccessException or OperationCanceledException or HttpRequestException)
        {
            _logger.LogError("Revoking key {KeyId} of service {ServiceId} after a failed binding failed: {Exception}", keyId, serviceId, ex.GetType().Name);
        }
    }

    /// <summary>A slug: 3 to 30 lowercase letters, digits or dashes, starting and ending with a letter or digit.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,28}[a-z0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
