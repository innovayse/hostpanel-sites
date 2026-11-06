using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>
/// The innovayse-sites calls the plugin makes with its Owner key: owners' sites, their targets, versions and the
/// publish to prod. Every call to that service goes through this port; a failure is an <see cref="UpstreamException"/>.
/// </summary>
internal interface ISitesApi
{
    /// <summary>Checks the key.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task WhoAmIAsync(CancellationToken ct);

    /// <summary>Creates a site.</summary>
    /// <param name="slug">Slug.</param>
    /// <param name="displayName">Name.</param>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    public Task<SiteInfo> CreateSiteAsync(string slug, string displayName, string ownerRef, CancellationToken ct);

    /// <summary>An owner's sites, the first hundred.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sites.</returns>
    public Task<IReadOnlyList<SiteInfo>> ListSitesAsync(string ownerRef, CancellationToken ct);

    /// <summary>One site.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    public Task<SiteInfo> GetSiteAsync(Guid siteId, CancellationToken ct);

    /// <summary>Sets a target of a site.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="body">The account and its key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetTargetAsync(Guid siteId, SiteTarget target, TargetBody body, CancellationToken ct);

    /// <summary>A page of a site's versions, newest first.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="pageNumber">1-based page.</param>
    /// <param name="pageSize">Page size.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    public Task<Page<VersionInfo>> ListVersionsAsync(Guid siteId, int pageNumber, int pageSize, CancellationToken ct);

    /// <summary>The version that produced a release, however old it is.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="releaseId">The release.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The version, or null when no version of the site holds that release.</returns>
    public Task<VersionInfo?> FindVersionByReleaseAsync(Guid siteId, string releaseId, CancellationToken ct);

    /// <summary>The fields of a version a customer may select, read from that version's own commit.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The elements.</returns>
    public Task<IReadOnlyList<SelectableElementInfo>> GetVersionElementsAsync(Guid siteId, int number, CancellationToken ct);

    /// <summary>Confines the versions committed from now on to elements selected on a version.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="baseVersion">The version the selection was made on.</param>
    /// <param name="paths">The selected element ids.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetEditScopeAsync(Guid siteId, int baseVersion, IReadOnlyList<string> paths, CancellationToken ct);

    /// <summary>Ends the confinement of a site's edits; versions committed under it stay confined.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ClearEditScopeAsync(Guid siteId, CancellationToken ct);

    /// <summary>Puts the release that was live on stage before the current one back.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="expectedVersion">The version the caller means to undo; another one live refuses the rollback.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> RollbackStageAsync(Guid siteId, int expectedVersion, CancellationToken ct);

    /// <summary>The newest deployment of a target, or null before the first.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="target">Stage or prod.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The deployment, or null.</returns>
    public Task<DeploymentInfo?> LatestDeploymentAsync(Guid siteId, SiteTarget target, CancellationToken ct);

    /// <summary>Publishes a version to prod.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> PublishAsync(Guid siteId, int number, CancellationToken ct);
}
