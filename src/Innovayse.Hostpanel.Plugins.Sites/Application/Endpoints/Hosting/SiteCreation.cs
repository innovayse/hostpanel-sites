using System.Net;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>
/// Creates the site of a live hosting service in the client's own hosting account: the live site and its private preview
/// are two websites of that one account. The creation is resumable. Each finished step is recorded as a
/// <see cref="SiteState"/> (<c>Targeted</c>, <c>WebsitesReady</c>, <c>LivePrepared</c>, <c>Ready</c>), so a call that
/// fails or is cut off by the host's time limit is finished by the next one from where it stopped, without a second site,
/// a second SSH key or a second database. What the account can do is checked first, before any step has a side effect.
/// </summary>
internal sealed partial class SiteCreation
{
    /// <summary>The longest site name.</summary>
    public const int MaxNameLength = 60;

    /// <summary>How long undoing a step after a failure may take; the caller's own token may already be cancelled.</summary>
    public static readonly TimeSpan UndoTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long one call may spend on creation steps before it hands the rest to the next call. The host cuts a plugin route
    /// at 30 seconds, and a cut call can leave a step half done, so the call stops at a step boundary well before that.
    /// </summary>
    public static readonly TimeSpan StepBudget = TimeSpan.FromSeconds(10);

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>The plugin-wide records, which say whether owner references can be made yet.</summary>
    private readonly PanelStore _panel;

    /// <summary>Shows the finished site.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Logger; handed ids, codes and exception types only.</summary>
    private readonly ILogger _logger;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SiteCreation"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="siteRoutes">Shows the finished site.</param>
    /// <param name="panel">The plugin-wide records.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">The clock.</param>
    public SiteCreation(ISitesApi sites, SiteRoutes siteRoutes, PanelStore panel, ILogger logger, TimeProvider time)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
        _panel = panel;
        _logger = logger;
        _time = time;
    }

    /// <summary>
    /// Creates the site, or finishes a creation an earlier call left unfinished. The first call carries the site's name and
    /// address name; once the site exists the later calls need no body.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The site, as <see cref="SiteRoutes.GetAsync"/> shows it; the step the next call does (<see cref="SiteRoutes.Progress"/>);
    /// or a problem.
    /// </returns>
    public async Task<PluginReply> CreateAsync(RouteContext route, CancellationToken ct)
    {
        var started = _time.GetUtcNow();
        var record = await route.Links.SiteAsync(route.ServiceId, ct);
        if (record is { State: SiteState.Ready })
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.CreateExists);
        }

        // A new site is made under the prefix the AI account gives, which is unknown before the owner first connects it.
        if (record is null && await _panel.ConnectedPrefixAsync(ct) is null)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.CreateUnavailable);
        }

        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteSuspended);
        }

        if (route.Services.Prod?.Domain?.Trim() is not { Length: > 0 } domain)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoDomain);
        }

        try
        {
            var (plan, refusal) = await HostingChecks.ReadAsync(route, ct);
            if (plan is null)
            {
                return refusal!;
            }

            SiteRecord current;
            if (record is { State: not SiteState.Creating } resumed)
            {
                current = resumed;
            }
            else
            {
                var (targeted, problem) = await TargetAsync(route, plan, record, domain, started, ct);
                if (targeted is null)
                {
                    return problem!;
                }

                current = targeted;
                if (OutOfTime(started))
                {
                    return _siteRoutes.Progress(route, current.State);
                }
            }

            if (current.State == SiteState.Targeted)
            {
                var (livePhp, previewPhp) = await EnsureWebsitesAsync(route, plan, domain, ct);
                current = await AdvanceAsync(route, current with { LivePhpCli = livePhp, PreviewPhpCli = previewPhp }, SiteState.WebsitesReady, ct);
                if (OutOfTime(started))
                {
                    return _siteRoutes.Progress(route, current.State);
                }
            }

            if (current.State == SiteState.WebsitesReady)
            {
                await PrepareEnvironmentAsync(route, plan, current.SiteId, SiteEnvironment.Prod, HostingLayout.LiveDatabaseLabel, current.LivePhpCli, ct);
                current = await AdvanceAsync(route, current, SiteState.LivePrepared, ct);
                if (OutOfTime(started))
                {
                    return _siteRoutes.Progress(route, current.State);
                }
            }

            if (current.State == SiteState.LivePrepared)
            {
                await PrepareEnvironmentAsync(route, plan, current.SiteId, SiteEnvironment.Preview, HostingLayout.PreviewDatabaseLabel, current.PreviewPhpCli, ct);
                await AdvanceAsync(route, current, SiteState.Ready, ct);
            }

            await route.Links.ForgetLaunchRefusedAsync(route.ServiceId, ct);
            _logger.LogInformation("The site of service {ServiceId} is ready.", route.ServiceId);
            return await _siteRoutes.ReadAsync(route, ct, Texts.Get(TextKeys.CreateDone, route.Language));
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Creating the site of service {ServiceId} stopped upstream: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            if (ex.Code == UpstreamCodes.LaunchAccessForbidden)
            {
                // Kept for the admin service panel, so the operator sees the client is not admitted.
                await route.Links.SaveLaunchRefusedAsync(route.ServiceId, _time.GetUtcNow(), ct);
            }

            return ex.Code switch
            {
                UpstreamCodes.LaunchAccessForbidden => route.Problem(HttpStatusCode.Forbidden, TextKeys.SiteLaunchForbidden),
                UpstreamCodes.SiteSlugExists => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateSlugTaken),
                UpstreamCodes.HostingTargetShared => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateTargetShared),
                _ => route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable),
            };
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("The host refused hosting access for service {ServiceId}: {Failure}", route.ServiceId, ex.Failure);
            return HostAccessProblems.Reply(route, ex.Failure);
        }
    }

    /// <summary>
    /// Moves a ready site to the domain its hosting service has now, after the service's domain was changed: the live and the
    /// stage website are made under the new names, a new deploy key is issued and the site service is told the new domain and
    /// stage domain with it, and only then is the old key revoked. The databases, the versions and the releases stay; the old
    /// websites are left in the account for the operator to remove. A redeploy afterwards writes the new address into the site.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence naming the new domain, or a problem.</returns>
    public async Task<PluginReply> ResyncAsync(RouteContext route, CancellationToken ct)
    {
        if (!route.Services.ProdIsActive)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SiteSuspended);
        }

        if (route.Services.Prod?.Domain?.Trim() is not { Length: > 0 } domain)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoDomain);
        }

        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        var record = (await route.Links.SiteAsync(route.ServiceId, ct))!;
        try
        {
            var (plan, refusal) = await HostingChecks.ReadAsync(route, ct);
            if (plan is null)
            {
                return refusal!;
            }

            var previewDomain = HostingLayout.PreviewDomain(domain, plan.SharedZones);
            if (string.Equals(site.Prod?.Domain, domain, StringComparison.OrdinalIgnoreCase)
                && string.Equals(site.Prod?.PreviewDomain, previewDomain, StringComparison.OrdinalIgnoreCase))
            {
                return route.Problem(HttpStatusCode.Conflict, TextKeys.ResyncNothing);
            }

            var (livePhp, previewPhp) = await EnsureWebsitesAsync(route, plan, domain, ct);
            var host = route.Call.Host;
            var access = await host.IssueSshAccessAsync(route.ServiceId, HostingLayout.KeyLabel, ct);
            try
            {
                await _sites.SetTargetAsync(
                    site.Id, new TargetBody(access.Host, access.Port, access.Username, domain, access.PrivateKey, previewDomain), ct);
            }
            catch (Exception failure)
            {
                await UndoAfterFailureAsync(token => host.RevokeSshAccessAsync(route.ServiceId, access.KeyId, token), "SSH key", route.ServiceId);
                ExceptionDispatchInfo.Capture(failure).Throw();
                throw;
            }

            await route.Links.SaveSiteAsync(
                route.ServiceId,
                record with { ProdKeyId = access.KeyId, LivePhpCli = livePhp ?? record.LivePhpCli, PreviewPhpCli = previewPhp ?? record.PreviewPhpCli },
                ct);
            if (record.ProdKeyId is { } old && old != access.KeyId)
            {
                // The site service holds the new key now, so the old one only gives access nobody uses.
                await UndoAfterFailureAsync(token => RevokeIfPresentAsync(host, route.ServiceId, old, token), "old SSH key", route.ServiceId);
            }

            _logger.LogInformation("The site of service {ServiceId} was moved to the service's current domain.", route.ServiceId);
            return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.ResyncDone, route.Language, domain)));
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("Moving the site of service {ServiceId} stopped upstream: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            return ex.Code switch
            {
                UpstreamCodes.HostingTargetShared => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateTargetShared),
                UpstreamCodes.LaunchAccessForbidden => route.Problem(HttpStatusCode.Forbidden, TextKeys.SiteLaunchForbidden),
                _ => route.Problem(HttpStatusCode.BadGateway, TextKeys.SiteUnavailable),
            };
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("The host refused hosting access for service {ServiceId}: {Failure}", route.ServiceId, ex.Failure);
            return HostAccessProblems.Reply(route, ex.Failure);
        }
    }

    /// <summary>Revokes a key; one the host no longer has counts as revoked.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The hosting service.</param>
    /// <param name="keyId">The key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private static async Task RevokeIfPresentAsync(IPluginHostApi host, int serviceId, Guid keyId, CancellationToken ct)
    {
        try
        {
            await host.RevokeSshAccessAsync(serviceId, keyId, ct);
        }
        catch (PluginHostAccessException ex) when (ex.Failure == PluginHostAccessFailure.NotFound)
        {
            // Already gone.
        }
    }

    /// <summary>
    /// Whether this call has used its <see cref="StepBudget"/>. A call that has ends with the step the next one does, and the
    /// page sends that next call by itself, which resumes from the step the record names. The budget is checked only between
    /// steps, so one slow step can still carry a call past it.
    /// </summary>
    /// <param name="started">When the call began.</param>
    /// <returns>True when no further step may begin in this call.</returns>
    private bool OutOfTime(DateTimeOffset started) => _time.GetUtcNow() - started >= StepBudget;

    /// <summary>
    /// The first part: creates the site unless the record already names one, and binds it to the hosting account with a deploy
    /// key and the preview domain. Used for a new creation and for one that never got past it. A record that names a site
    /// needs no body, because the name and the address name were used when the site was made.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="record">The record of an earlier attempt, or null.</param>
    /// <param name="domain">The service's domain.</param>
    /// <param name="started">When the call began.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The record, bound and saved as <c>Targeted</c> (or still <c>Creating</c> when the budget ran out after a stale key was
    /// revoked); or the problem that ends the call.
    /// </returns>
    private async Task<(SiteRecord? Record, PluginReply? Problem)> TargetAsync(
        RouteContext route, HostingPlan plan, SiteRecord? record, string domain, DateTimeOffset started, CancellationToken ct)
    {
        var current = record ?? new SiteRecord(Guid.Empty, null, SiteState.Creating, _time.GetUtcNow());
        if (current.SiteId == Guid.Empty)
        {
            var (made, problem) = await MakeSiteAsync(route, current, ct);
            if (made is null)
            {
                return (null, problem);
            }

            current = made;
        }

        return (await BindAsync(route, plan, current, domain, started, ct), null);
    }

    /// <summary>
    /// Checks the name and slug of the body, records the creation as begun, and makes the site (or takes the client's site of
    /// that slug that an earlier attempt made) and records its id.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="record">The record, which names no site yet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record with the site's id, saved; or the problem that ends the call.</returns>
    private async Task<(SiteRecord? Record, PluginReply? Problem)> MakeSiteAsync(RouteContext route, SiteRecord record, CancellationToken ct)
    {
        if (route.Body() is not { } body)
        {
            return (null, route.Problem(HttpStatusCode.BadRequest, TextKeys.CreateBadBody));
        }

        var name = Text(body, "name")?.Trim();
        var slug = Text(body, "slug")?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
        {
            return (null, route.Problem(HttpStatusCode.BadRequest, TextKeys.CreateBadName, MaxNameLength));
        }

        if (slug is null || !SlugPattern().IsMatch(slug))
        {
            return (null, route.Problem(HttpStatusCode.BadRequest, TextKeys.CreateBadSlug));
        }

        await route.Links.SaveSiteAsync(route.ServiceId, record, ct);
        var existing = (await _sites.ListSitesAsync(route.Owner, ct)).FirstOrDefault(site => site.Slug == slug);
        var site = existing ?? await _sites.CreateSiteAsync(slug, name, route.Owner, ct);
        var current = record with { SiteId = site.Id };
        await route.Links.SaveSiteAsync(route.ServiceId, current, ct);
        return (current, null);
    }

    /// <summary>
    /// Gives the site its deploy key: a key from an earlier attempt is revoked (its private half is gone), a new one is
    /// issued, recorded in the plugin store and handed to the site service, and revoked again when anything after the issue
    /// fails. Because it is recorded before it is used, a key whose revoke fails as well (a slow or gone SSH agent, a
    /// cancelled call) is still known, and the next attempt revokes it first.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="record">The record, with the site.</param>
    /// <param name="domain">The service's domain.</param>
    /// <param name="started">When the call began.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, saved as <c>Targeted</c>; or, when the budget ran out after the stale key was revoked, as it stood.</returns>
    private async Task<SiteRecord> BindAsync(RouteContext route, HostingPlan plan, SiteRecord record, string domain, DateTimeOffset started, CancellationToken ct)
    {
        var host = route.Call.Host;
        if (record.ProdKeyId is { } stale)
        {
            try
            {
                await host.RevokeSshAccessAsync(route.ServiceId, stale, ct);
            }
            catch (PluginHostAccessException ex) when (ex.Failure == PluginHostAccessFailure.NotFound)
            {
                // Already revoked when the earlier attempt failed.
            }

            // The revoke and the issue never share one call, so a cut call cannot leave a revoked key recorded or a new key unrecorded.
            record = record with { ProdKeyId = null };
            await route.Links.SaveSiteAsync(route.ServiceId, record, ct);
            if (OutOfTime(started))
            {
                return record;
            }
        }

        var access = await host.IssueSshAccessAsync(route.ServiceId, HostingLayout.KeyLabel, ct);
        var current = record with { ProdKeyId = access.KeyId };
        try
        {
            await route.Links.SaveSiteAsync(route.ServiceId, current, ct);
            await _sites.SetTargetAsync(
                current.SiteId,
                new TargetBody(access.Host, access.Port, access.Username, domain, access.PrivateKey, HostingLayout.PreviewDomain(domain, plan.SharedZones)),
                ct);
        }
        catch (Exception failure)
        {
            await UndoAfterFailureAsync(token => host.RevokeSshAccessAsync(route.ServiceId, access.KeyId, token), "SSH key", route.ServiceId);
            ExceptionDispatchInfo.Capture(failure).Throw();
            throw;
        }

        return await AdvanceAsync(route, current, SiteState.Targeted, ct);
    }

    /// <summary>Makes sure the live and the preview website exist in the account, as the layout says; the host repeats safely.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="domain">The service's domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The PHP command line the host reported for the live and the preview website; the deployer runs artisan with it.</returns>
    private static async Task<(string? Live, string? Preview)> EnsureWebsitesAsync(RouteContext route, HostingPlan plan, string domain, CancellationToken ct)
    {
        var live = await plan.Host.EnsureWebsiteAsync(route.ServiceId, LiveWebsite(plan, domain), ct);
        var preview = await plan.Host.EnsureWebsiteAsync(route.ServiceId, PreviewWebsite(plan, domain), ct);
        return (live.PhpCliPath, preview.PhpCliPath);
    }

    /// <summary>The live website: the service's domain on the live document root.</summary>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="domain">The service's domain.</param>
    /// <returns>The website spec.</returns>
    private static PluginWebsiteSpec LiveWebsite(HostingPlan plan, string domain)
    {
        // The document roots are symbolic links the deployer switches on each release, which the host must be told about.
        return new PluginWebsiteSpec(domain, HostingLayout.LiveRoot, plan.PhpVersion, true);
    }

    /// <summary>The private preview's website: its own domain on the preview document root.</summary>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="domain">The service's domain.</param>
    /// <returns>The website spec.</returns>
    private static PluginWebsiteSpec PreviewWebsite(HostingPlan plan, string domain)
    {
        return new PluginWebsiteSpec(HostingLayout.PreviewDomain(domain, plan.SharedZones), HostingLayout.PreviewRoot, plan.PhpVersion, true);
    }

    /// <summary>
    /// Gives one environment its database and has the site service set the environment up with it. The host returns a
    /// database's password only when it creates it, and the plugin keeps none, so a database that already exists (an earlier
    /// attempt created it and never got it prepared) is removed and made again. The password lives in memory for this call
    /// only; when preparing fails the fresh database is removed again, so no database is left that nobody can open.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="plan">What the hosting offers.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <param name="label">What the database is for.</param>
    /// <param name="phpCliPath">The PHP command line the host reported for the environment's website, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="PluginHostAccessException">The host refused, or answered no password for a database it just created.</exception>
    private async Task PrepareEnvironmentAsync(
        RouteContext route, HostingPlan plan, Guid siteId, SiteEnvironment environment, string label, string? phpCliPath, CancellationToken ct)
    {
        var host = plan.Host;
        var database = await host.EnsureDatabaseAsync(route.ServiceId, label, ct);
        if (database.Password is null)
        {
            await host.RemoveDatabaseAsync(route.ServiceId, database.Id, ct);
            database = await host.EnsureDatabaseAsync(route.ServiceId, label, ct);
        }

        if (database.Password is not { } password)
        {
            // A database made a moment ago with no password breaks the host's contract; it is not left behind unusable.
            await UndoAfterFailureAsync(token => host.RemoveDatabaseAsync(route.ServiceId, database.Id, token), "database", route.ServiceId);
            throw new PluginHostAccessException(PluginHostAccessFailure.ServerUnavailable);
        }

        try
        {
            await _sites.PrepareAsync(
                siteId, environment, new PrepareBody(database.Host, database.Port, database.Name, database.Username, password, phpCliPath), ct);
        }
        catch (Exception failure)
        {
            await UndoAfterFailureAsync(token => host.RemoveDatabaseAsync(route.ServiceId, database.Id, token), "database", route.ServiceId);
            ExceptionDispatchInfo.Capture(failure).Throw();
            throw;
        }
    }

    /// <summary>Records that a step is done.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="record">The record.</param>
    /// <param name="state">The state the creation reached.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved record.</returns>
    private static async Task<SiteRecord> AdvanceAsync(RouteContext route, SiteRecord record, SiteState state, CancellationToken ct)
    {
        var advanced = record with { State = state };
        await route.Links.SaveSiteAsync(route.ServiceId, advanced, ct);
        return advanced;
    }

    /// <summary>
    /// Undoes a step issued for a creation that failed, so nothing outlives the lost secret it was made with. The caller's
    /// token may already be cancelled, so the undo has its own bounded one. A failed undo is logged by step and exception
    /// type and does not hide the creation's own failure, which the caller rethrows.
    /// </summary>
    /// <param name="undo">The undo, given its own token.</param>
    /// <param name="step">What is undone, for the log.</param>
    /// <param name="serviceId">The hosting service.</param>
    /// <returns>A task.</returns>
    private async Task UndoAfterFailureAsync(Func<CancellationToken, Task> undo, string step, int serviceId)
    {
        using var limit = new CancellationTokenSource(UndoTimeout, _time);
        try
        {
            await undo(limit.Token);
        }
        catch (Exception ex) when (ex is PluginHostAccessException or OperationCanceledException or HttpRequestException)
        {
            _logger.LogError("Undoing the {Step} of service {ServiceId} after a failed creation failed: {Exception}", step, serviceId, ex.GetType().Name);
        }
    }

    /// <summary>A string property of the body.</summary>
    /// <param name="body">The body.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value, or null.</returns>
    private static string? Text(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>A slug: 3 to 30 lowercase letters, digits or dashes, starting and ending with a letter or digit.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,28}[a-z0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
