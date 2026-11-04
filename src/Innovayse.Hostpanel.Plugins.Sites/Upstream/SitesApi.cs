using System.Globalization;
using Innovayse.Hostpanel.Plugins.Sites.Owners;

namespace Innovayse.Hostpanel.Plugins.Sites.Upstream;

/// <summary>The environments of a site; the path segment of <c>PUT .../targets/{environment}</c>.</summary>
internal enum SiteTarget
{
    /// <summary>Where every version is previewed.</summary>
    Stage,

    /// <summary>The live site.</summary>
    Prod,
}

/// <summary>A hosting account a site deploys to, as innovayse-sites shows it (never its key).</summary>
/// <param name="Host">SSH host.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">Account user.</param>
/// <param name="Domain">The account's domain.</param>
/// <param name="HasKey">Whether a key is set.</param>
internal sealed record TargetInfo(string Host, int Port, string User, string Domain, bool HasKey);

/// <summary>A site as innovayse-sites shows it.</summary>
/// <param name="Id">Site id.</param>
/// <param name="Slug">Slug.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="OwnerRef">Owner.</param>
/// <param name="Status">Lifecycle status.</param>
/// <param name="Stage">Stage target, once set.</param>
/// <param name="Prod">Prod target, once set.</param>
/// <param name="LastVersionNumber">Latest version number.</param>
/// <param name="LiveStageRelease">Release live on stage, or null.</param>
/// <param name="LiveProdRelease">Release live on prod, or null.</param>
internal sealed record SiteInfo(
    Guid Id,
    string Slug,
    string DisplayName,
    string OwnerRef,
    string Status,
    TargetInfo? Stage,
    TargetInfo? Prod,
    int LastVersionNumber,
    string? LiveStageRelease,
    string? LiveProdRelease);

/// <summary>A version of a site.</summary>
/// <param name="Number">Number within the site.</param>
/// <param name="Message">Commit message.</param>
/// <param name="Status">Check and build status.</param>
/// <param name="ReleaseId">The release its build chose, or null.</param>
/// <param name="CreatedAt">When it was recorded.</param>
internal sealed record VersionInfo(int Number, string? Message, string Status, string? ReleaseId, DateTimeOffset CreatedAt);

/// <summary>A page of items.</summary>
/// <typeparam name="T">The item.</typeparam>
/// <param name="Items">The items.</param>
/// <param name="PageNumber">1-based page.</param>
/// <param name="PageSize">Page size.</param>
/// <param name="TotalCount">All items.</param>
internal sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);

/// <summary>A deployment innovayse-sites started.</summary>
/// <param name="Id">Deployment id.</param>
/// <param name="VersionNumber">The version deployed.</param>
/// <param name="Status">Its status.</param>
internal sealed record DeploymentInfo(Guid Id, int VersionNumber, string Status);

/// <summary>The body of <c>PUT .../targets/{environment}</c>.</summary>
/// <param name="Host">SSH host.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">Account user.</param>
/// <param name="Domain">The account's domain.</param>
/// <param name="PrivateKey">The deploy key, OpenSSH, unencrypted; sent once and kept nowhere by the plugin.</param>
internal sealed record TargetBody(string Host, int Port, string User, string Domain, string PrivateKey)
{
    /// <summary>Describes the target without its key.</summary>
    /// <returns>The address.</returns>
    public override string ToString() => $"{User}@{Host}:{Port} ({Domain})";
}

/// <summary>
/// The innovayse-sites calls the plugin makes, with its Owner key (<c>X-Api-Key</c>, scopes up to
/// <c>sites:publish</c>): owners' sites, their targets, versions and the publish to prod. Owner references are
/// normalised before they are sent.
/// </summary>
internal sealed class SitesApi : UpstreamClient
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
