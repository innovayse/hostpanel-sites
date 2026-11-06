using System.Globalization;
using System.Net;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The innovayse-sites calls the plugin makes, with its Owner key (<c>X-Api-Key</c>, scopes up to
/// <c>sites:publish</c>): owners' sites, their targets, versions and the publish to prod. Owner references are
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

    /// <summary>The sites collection.</summary>
    private const string SitesRoute = "api/v1/sites";

    /// <summary>
    /// How many of an owner's sites one listing reads: the first page only, sized so one owner's sites fit in it.
    /// </summary>
    private const int OwnerSitesPageSize = 100;

    /// <summary>Initializes a new instance of the <see cref="SitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">innovayse-sites: its address, the Owner key and the call time limit.</param>
    public SitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint)
        : base(clients, endpoint)
    {
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => ApiKeyHeader;

    /// <summary>Checks the key: succeeds when innovayse-sites accepts it.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused the key, failed or did not answer in time.</exception>
    public Task WhoAmIAsync(CancellationToken ct) => SendAsync<object>(HttpMethod.Get, WhoAmIRoute, null, ct);

    /// <summary>Creates a site.</summary>
    /// <param name="slug">The URL-safe name asked for.</param>
    /// <param name="displayName">The name the owner gave the site.</param>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site innovayse-sites created.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public Task<SiteInfo> CreateSiteAsync(string slug, string displayName, string ownerRef, CancellationToken ct) =>
        SendForAsync<SiteInfo>(
            HttpMethod.Post, SitesRoute, new NewSiteBody(slug, displayName, OwnerRef.Normalize(ownerRef)), ct);

    /// <summary>An owner's sites, the first <see cref="OwnerSitesPageSize"/>.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sites; empty when the owner has none.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public async Task<IReadOnlyList<SiteInfo>> ListSitesAsync(string ownerRef, CancellationToken ct)
    {
        var owner = Uri.EscapeDataString(OwnerRef.Normalize(ownerRef));
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{SitesRoute}?ownerRef={owner}&pageNumber=1&pageSize={OwnerSitesPageSize}");
        return (await SendForAsync<Page<SiteInfo>>(HttpMethod.Get, path, null, ct)).Items;
    }

    /// <summary>One site.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused (404 when unknown), failed or timed out.</exception>
    public Task<SiteInfo> GetSiteAsync(Guid siteId, CancellationToken ct) =>
        SendForAsync<SiteInfo>(HttpMethod.Get, SitePath(siteId), null, ct);

    /// <summary>Sets a target of a site.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="body">The hosting account and its deploy key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not a defined target.</exception>
    public Task SetTargetAsync(Guid siteId, SiteTarget target, TargetBody body, CancellationToken ct)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture, $"{SitePath(siteId)}/targets/{target.ToPathSegment()}");
        return SendAsync<object>(HttpMethod.Put, path, body, ct);
    }

    /// <summary>A page of a site's versions, newest first.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="pageNumber">The 1-based page number.</param>
    /// <param name="pageSize">The most versions on the page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public Task<Page<VersionInfo>> ListVersionsAsync(Guid siteId, int pageNumber, int pageSize, CancellationToken ct)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{SitePath(siteId)}/versions?pageNumber={pageNumber}&pageSize={pageSize}");
        return SendForAsync<Page<VersionInfo>>(HttpMethod.Get, path, null, ct);
    }

    /// <summary>The version that produced a release, however old it is.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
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

    /// <summary>The fields of a version a customer may select.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="number">The version.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The elements.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public async Task<IReadOnlyList<SelectableElementInfo>> GetVersionElementsAsync(Guid siteId, int number, CancellationToken ct) =>
        await SendForAsync<List<SelectableElementInfo>>(HttpMethod.Get, $"{SitePath(siteId)}/versions/{number}/elements", null, ct);

    /// <summary>Confines the versions committed from now on to elements selected on a version.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="baseVersion">The version the selection was made on.</param>
    /// <param name="paths">The selected element ids.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public Task SetEditScopeAsync(Guid siteId, int baseVersion, IReadOnlyList<string> paths, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Put, $"{SitePath(siteId)}/edit-scope", new EditScopeBody(baseVersion, paths), ct);

    /// <summary>Ends the confinement of a site's edits.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public Task ClearEditScopeAsync(Guid siteId, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Delete, $"{SitePath(siteId)}/edit-scope", null, ct);

    /// <summary>Publishes a version to prod.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="number">The number of the version to publish.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public Task<DeploymentInfo> PublishAsync(Guid siteId, int number, CancellationToken ct)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"{SitePath(siteId)}/versions/{number}/publish");
        return SendForAsync<DeploymentInfo>(HttpMethod.Post, path, null, ct);
    }

    /// <summary>Puts the release that was live on stage before the current one back.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="expectedVersion">The version the caller means to undo.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused (409 with nothing to go back to or another version live), failed or timed out.</exception>
    public Task<DeploymentInfo> RollbackStageAsync(Guid siteId, int expectedVersion, CancellationToken ct) =>
        SendForAsync<DeploymentInfo>(HttpMethod.Post, $"{SitePath(siteId)}/stage/rollback", new RollbackBody(expectedVersion), ct);

    /// <summary>The newest deployment of a target.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The deployment, or null before the first.</returns>
    /// <exception cref="UpstreamException">innovayse-sites refused, failed or did not answer in time.</exception>
    public async Task<DeploymentInfo?> LatestDeploymentAsync(Guid siteId, SiteTarget target, CancellationToken ct)
    {
        var path = $"{SitePath(siteId)}/deployments?environment={target}&pageNumber=1&pageSize=1";
        return (await SendForAsync<Page<DeploymentInfo>>(HttpMethod.Get, path, null, ct)).Items.FirstOrDefault();
    }

    /// <summary>The path of one site.</summary>
    /// <param name="siteId">The site's id in innovayse-sites.</param>
    /// <returns>The path, e.g. <c>api/v1/sites/{id}</c>.</returns>
    private static string SitePath(Guid siteId) =>
        string.Create(CultureInfo.InvariantCulture, $"{SitesRoute}/{siteId}");
}
