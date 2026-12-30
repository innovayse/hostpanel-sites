using System.Globalization;
using System.Net;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The calls the plugin makes to the site service, with its Owner key (<c>X-Api-Key</c>, scopes up to
/// <c>sites:publish</c>): owners' sites, their hosting account, the preparing of each environment in it, versions, the
/// preview link and the publish to prod. Owner references are
/// normalised before they are sent.
/// </summary>
internal sealed class SitesApi : UpstreamClient, ISitesApi
{
    /// <summary>The named client.</summary>
    public const string ClientName = "innovayse-sites";

    /// <summary>The header the Owner key goes in.</summary>
    private const string ApiKeyHeader = "X-Api-Key";

    /// <summary>The route that answers who the key belongs to; used only to prove the key works.</summary>
    private const string WhoAmIRoute = "api/v1/access/whoami";

    /// <summary>The launch allow-list.</summary>
    private const string AllowedOwnersRoute = "api/v1/access/allowed-owners";

    /// <summary>The sites collection.</summary>
    private const string SitesRoute = "api/v1/sites";

    /// <summary>
    /// How many of an owner's sites one listing reads: the first page only, sized so one owner's sites fit in it.
    /// </summary>
    private const int OwnerSitesPageSize = 100;

    /// <summary>Initializes a new instance of the <see cref="SitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">The site service: its address, the Owner key and the call time limit.</param>
    public SitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint)
        : base(clients, endpoint)
    {
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => ApiKeyHeader;

    /// <summary>Checks the key: succeeds when the site service accepts it.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused the key, failed or did not answer in time.</exception>
    public Task WhoAmIAsync(CancellationToken ct) => SendAsync<object>(HttpMethod.Get, WhoAmIRoute, null, ct);

    /// <summary>Creates a site.</summary>
    /// <param name="slug">The URL-safe name asked for.</param>
    /// <param name="displayName">The name the owner gave the site.</param>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site the site service created.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task<SiteInfo> CreateSiteAsync(string slug, string displayName, string ownerRef, CancellationToken ct) =>
        SendSiteAsync(HttpMethod.Post, SitesRoute, new NewSiteBody(slug, displayName, OwnerRef.Normalize(ownerRef)), ct);

    /// <summary>Whether an owner is on the launch allow-list.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is compared.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True when the owner is admitted.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public async Task<bool> IsOwnerAllowedAsync(string ownerRef, CancellationToken ct)
    {
        var owner = OwnerRef.Normalize(ownerRef);
        var allowed = await SendForAsync<List<AllowedOwnerBody>>(HttpMethod.Get, AllowedOwnersRoute, null, ct);
        return allowed.Exists(entry => string.Equals(entry.OwnerRef, owner, StringComparison.Ordinal));
    }

    /// <summary>Puts an owner on the launch allow-list; one already on it stays there.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused otherwise, failed or did not answer in time.</exception>
    public async Task AllowOwnerAsync(string ownerRef, CancellationToken ct)
    {
        try
        {
            await SendAsync<object>(HttpMethod.Post, AllowedOwnersRoute, new AllowedOwnerBody(OwnerRef.Normalize(ownerRef)), ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.AllowedOwnerExists)
        {
            // Admitted already, by another page or call: what was asked for holds.
        }
    }

    /// <summary>Takes an owner off the launch allow-list; one not on it is left as it is.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused otherwise, failed or did not answer in time.</exception>
    public async Task RemoveAllowedOwnerAsync(string ownerRef, CancellationToken ct)
    {
        try
        {
            await SendAsync<object>(HttpMethod.Delete, $"{AllowedOwnersRoute}/{Uri.EscapeDataString(OwnerRef.Normalize(ownerRef))}", null, ct);
        }
        catch (UpstreamException ex) when (ex.Code == UpstreamCodes.AllowedOwnerNotFound)
        {
            // Off the list already: what was asked for holds.
        }
    }

    /// <summary>Reads every site, page by page, until one is under the prefix.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True when a site's owner reference starts with the prefix and its separator.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public async Task<bool> HasSitesOfPrefixAsync(string prefix, CancellationToken ct)
    {
        var start = OwnerRef.Normalize(prefix) + ":";
        for (var number = 1; ; number++)
        {
            var path = string.Create(
                CultureInfo.InvariantCulture, $"{SitesRoute}?pageNumber={number}&pageSize={OwnerSitesPageSize}");
            var page = await SendForAsync<Page<SiteBody>>(HttpMethod.Get, path, null, ct);
            if (page.Items.Any(site => OwnerRef.Normalize(site.OwnerRef).StartsWith(start, StringComparison.Ordinal)))
            {
                return true;
            }

            if (page.Items.Count == 0 || (long)number * OwnerSitesPageSize >= page.TotalCount)
            {
                return false;
            }
        }
    }

    /// <summary>An owner's sites, the first <see cref="OwnerSitesPageSize"/>.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sites; empty when the owner has none.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public async Task<IReadOnlyList<SiteInfo>> ListSitesAsync(string ownerRef, CancellationToken ct)
    {
        var owner = Uri.EscapeDataString(OwnerRef.Normalize(ownerRef));
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{SitesRoute}?ownerRef={owner}&pageNumber=1&pageSize={OwnerSitesPageSize}");
        return [.. (await SendForAsync<Page<SiteBody>>(HttpMethod.Get, path, null, ct)).Items.Select(site => site.ToInfo())];
    }

    /// <summary>One site.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    /// <exception cref="UpstreamException">The site service refused (404 when unknown), failed or timed out.</exception>
    public Task<SiteInfo> GetSiteAsync(Guid siteId, CancellationToken ct) =>
        SendSiteAsync(HttpMethod.Get, SitePath(siteId), null, ct);

    /// <summary>Sets the hosting account of a site.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="body">The hosting account, its deploy key and the preview domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task SetTargetAsync(Guid siteId, TargetBody body, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Put, $"{SitePath(siteId)}/targets/{SiteEnvironment.Prod.ToPathSegment()}", body, ct);

    /// <summary>Sets up one environment in the site's hosting account.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <param name="body">The environment's database.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="environment"/> is not a defined environment.</exception>
    public Task PrepareAsync(Guid siteId, SiteEnvironment environment, PrepareBody body, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, $"{SitePath(siteId)}/{environment.ToPathSegment()}/prepare", body, ct);

    /// <summary>Issues a link that opens the site's private preview.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link and its expiry.</returns>
    /// <exception cref="UpstreamException">The site service refused (409 while no preview domain is set), failed or did not answer in time.</exception>
    public Task<PreviewLinkInfo> IssuePreviewLinkAsync(Guid siteId, CancellationToken ct) =>
        SendForAsync<PreviewLinkInfo>(HttpMethod.Post, $"{SitePath(siteId)}/preview-link", null, ct);

    /// <summary>Issues a link that signs the owner in to the admin of the live site.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="email">The address the owner is signed in with.</param>
    /// <param name="frameOrigin">The one origin that may frame the admin this link opens, or null for a link opened in a tab.</param>
    /// <param name="environment">The preview or the live site, whose admin the link opens.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link and its expiry.</returns>
    /// <exception cref="UpstreamException">The site service refused (409 before the first publish), failed or did not answer in time.</exception>
    public Task<PreviewLinkInfo> IssueAdminLinkAsync(Guid siteId, string email, string? frameOrigin, SiteEnvironment environment, CancellationToken ct) =>
        SendForAsync<PreviewLinkInfo>(
            HttpMethod.Post,
            $"{SitePath(siteId)}/admin-link",
            new AdminLinkBody(email, frameOrigin, environment == SiteEnvironment.Prod ? null : environment.ToPathSegment()),
            ct);

    /// <summary>Sets the one origin allowed to frame the site's private preview.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="origin">The origin, <c>https://host[:port]</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task SetPreviewFrameOriginAsync(Guid siteId, string origin, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Put, $"{SitePath(siteId)}/preview-frame-origin", new PreviewFrameOriginBody(origin), ct);

    /// <summary>A page of a site's versions, newest first.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="pageNumber">The 1-based page number.</param>
    /// <param name="pageSize">The most versions on the page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task<Page<VersionInfo>> ListVersionsAsync(Guid siteId, int pageNumber, int pageSize, CancellationToken ct)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{SitePath(siteId)}/versions?pageNumber={pageNumber}&pageSize={pageSize}");
        return SendForAsync<Page<VersionInfo>>(HttpMethod.Get, path, null, ct);
    }

    /// <summary>The version that produced a release, however old it is.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="releaseId">The release.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The version, or null when no version of the site holds that release.</returns>
    public async Task<VersionInfo?> FindVersionByReleaseAsync(Guid siteId, string releaseId, CancellationToken ct)
    {
        try
        {
            return await SendForAsync<VersionInfo>(
                HttpMethod.Get, $"{SitePath(siteId)}/versions/by-release/{Uri.EscapeDataString(releaseId)}", null, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>The fields of a version a customer may select on the preview.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="number">The version.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The elements, or null when the site service does not know that version.</returns>
    /// <exception cref="UpstreamException">The site service refused otherwise, failed or did not answer in time.</exception>
    public async Task<IReadOnlyList<ElementInfo>?> ListElementsAsync(Guid siteId, int number, CancellationToken ct)
    {
        try
        {
            var path = string.Create(CultureInfo.InvariantCulture, $"{SitePath(siteId)}/versions/{number}/elements");
            return await SendForAsync<List<ElementInfo>>(HttpMethod.Get, path, null, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Confines the versions committed from now on to elements selected on a version.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="baseVersion">The version the selection was made on.</param>
    /// <param name="paths">The selected element ids.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task SetEditScopeAsync(Guid siteId, int baseVersion, IReadOnlyList<string> paths, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Put, $"{SitePath(siteId)}/edit-scope", new EditScopeBody(baseVersion, paths), ct);

    /// <summary>Ends the confinement of a site's edits.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task ClearEditScopeAsync(Guid siteId, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Delete, $"{SitePath(siteId)}/edit-scope", null, ct);

    /// <summary>Publishes a version to prod.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="number">The number of the version to publish.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task<DeploymentInfo> PublishAsync(Guid siteId, int number, CancellationToken ct)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"{SitePath(siteId)}/versions/{number}/publish");
        return SendForAsync<DeploymentInfo>(HttpMethod.Post, path, null, ct);
    }

    /// <summary>Removes a version the site no longer needs; its commit stays in the history.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="number">The number of the version to remove.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    public Task RemoveVersionAsync(Guid siteId, int number, CancellationToken ct)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"{SitePath(siteId)}/versions/{number}");
        return SendAsync<object>(HttpMethod.Delete, path, null, ct);
    }

    /// <summary>Puts the release that was live on the preview before the current one back.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="expectedVersion">The version the caller means to undo.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">The site service refused (409 with nothing to go back to or another version live), failed or timed out.</exception>
    public Task<DeploymentInfo> RollbackPreviewAsync(Guid siteId, int expectedVersion, CancellationToken ct) =>
        SendForAsync<DeploymentInfo>(HttpMethod.Post, $"{SitePath(siteId)}/{SiteEnvironment.Preview.ToPathSegment()}/rollback", new RollbackBody(expectedVersion), ct);

    /// <summary>Puts a built version on the preview.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="number">The number of the version to put on the preview.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">The site service refused (404 for a version it does not hold, 409 for one not built or a deployment under way), failed or timed out.</exception>
    public Task<DeploymentInfo> DeployPreviewAsync(Guid siteId, int number, CancellationToken ct)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"{SitePath(siteId)}/versions/{number}/deploy-{SiteEnvironment.Preview.ToPathSegment()}");
        return SendForAsync<DeploymentInfo>(HttpMethod.Post, path, null, ct);
    }

    /// <summary>Puts the release that was live before the current one back on the live site.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="expectedVersion">The version the caller means to undo.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">The site service refused (409 with nothing to go back to or another version live), failed or timed out.</exception>
    public Task<DeploymentInfo> RollbackProdAsync(Guid siteId, int expectedVersion, CancellationToken ct) =>
        SendForAsync<DeploymentInfo>(HttpMethod.Post, $"{SitePath(siteId)}/{SiteEnvironment.Prod.ToPathSegment()}/rollback", new RollbackBody(expectedVersion), ct);

    /// <summary>The newest deployment of an environment.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The deployment, or null before the first.</returns>
    /// <exception cref="UpstreamException">The site service refused, failed or did not answer in time.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="environment"/> is not a defined environment.</exception>
    public async Task<DeploymentInfo?> LatestDeploymentAsync(Guid siteId, SiteEnvironment environment, CancellationToken ct)
    {
        var path = $"{SitePath(siteId)}/deployments?environment={environment.ToPathSegment()}&pageNumber=1&pageSize=1";
        return (await SendForAsync<Page<DeploymentInfo>>(HttpMethod.Get, path, null, ct)).Items.FirstOrDefault();
    }

    /// <summary>Sends a request whose answer is one site and reads it in the plugin's vocabulary.</summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path, relative to the base address.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    private async Task<SiteInfo> SendSiteAsync(HttpMethod method, string path, object? body, CancellationToken ct) =>
        (await SendForAsync<SiteBody>(method, path, body, ct)).ToInfo();

    /// <summary>The path of one site.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <returns>The path, e.g. <c>api/v1/sites/{id}</c>.</returns>
    private static string SitePath(Guid siteId) =>
        string.Create(CultureInfo.InvariantCulture, $"{SitesRoute}/{siteId}");
}
