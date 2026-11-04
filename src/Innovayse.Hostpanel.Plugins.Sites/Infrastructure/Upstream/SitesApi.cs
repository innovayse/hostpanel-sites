using System.Globalization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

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

    /// <summary>Initializes a new instance of the <see cref="SitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">innovayse-sites.</param>
    public SitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint)
        : base(clients, endpoint)
    {
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => "X-Api-Key";

    /// <summary>Checks the key.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task WhoAmIAsync(CancellationToken ct) => SendAsync<object>(HttpMethod.Get, "api/v1/access/whoami", null, ct);

    /// <summary>Creates a site.</summary>
    /// <param name="slug">Slug.</param>
    /// <param name="displayName">Name.</param>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    public async Task<SiteInfo> CreateSiteAsync(string slug, string displayName, string ownerRef, CancellationToken ct) =>
        (await SendAsync<SiteInfo>(HttpMethod.Post, "api/v1/sites", new { slug, displayName, ownerRef = OwnerRef.Normalize(ownerRef) }, ct))!;

    /// <summary>An owner's sites, the first hundred.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sites.</returns>
    public async Task<IReadOnlyList<SiteInfo>> ListSitesAsync(string ownerRef, CancellationToken ct) =>
        (await SendAsync<Page<SiteInfo>>(
            HttpMethod.Get, $"api/v1/sites?ownerRef={Uri.EscapeDataString(OwnerRef.Normalize(ownerRef))}&pageNumber=1&pageSize=100", null, ct))!.Items;

    /// <summary>One site.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    public async Task<SiteInfo> GetSiteAsync(Guid siteId, CancellationToken ct) =>
        (await SendAsync<SiteInfo>(HttpMethod.Get, $"api/v1/sites/{siteId}", null, ct))!;

    /// <summary>Sets a target of a site.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="body">The account and its key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetTargetAsync(Guid siteId, SiteTarget target, TargetBody body, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Put, $"api/v1/sites/{siteId}/targets/{target.ToString().ToLowerInvariant()}", body, ct);

    /// <summary>A page of a site's versions, newest first.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="pageNumber">1-based page.</param>
    /// <param name="pageSize">Page size.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    public async Task<Page<VersionInfo>> ListVersionsAsync(Guid siteId, int pageNumber, int pageSize, CancellationToken ct) =>
        (await SendAsync<Page<VersionInfo>>(
            HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"api/v1/sites/{siteId}/versions?pageNumber={pageNumber}&pageSize={pageSize}"),
            null,
            ct))!;

    /// <summary>Publishes a version to prod.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public async Task<DeploymentInfo> PublishAsync(Guid siteId, int number, CancellationToken ct) =>
        (await SendAsync<DeploymentInfo>(
            HttpMethod.Post, string.Create(CultureInfo.InvariantCulture, $"api/v1/sites/{siteId}/versions/{number}/publish"), null, ct))!;
}
