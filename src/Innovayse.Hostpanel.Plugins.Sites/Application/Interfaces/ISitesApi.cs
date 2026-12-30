using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to the site service with its Owner key: owners' sites, their hosting account, the preparing of
/// each environment in it, versions, the preview link and the publish to prod. Every call to that service goes through this port; a failure is an <see cref="UpstreamException"/>.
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

    /// <summary>Whether an owner is on the launch allow-list, so the site service lets them build sites.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True when the owner is admitted.</returns>
    public Task<bool> IsOwnerAllowedAsync(string ownerRef, CancellationToken ct);

    /// <summary>Puts an owner on the launch allow-list; one already on it stays there.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task AllowOwnerAsync(string ownerRef, CancellationToken ct);

    /// <summary>Takes an owner off the launch allow-list; one not on it is left as it is.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task RemoveAllowedOwnerAsync(string ownerRef, CancellationToken ct);

    /// <summary>An owner's sites, the first hundred.</summary>
    /// <param name="ownerRef">Owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sites.</returns>
    public Task<IReadOnlyList<SiteInfo>> ListSitesAsync(string ownerRef, CancellationToken ct);

    /// <summary>Whether any site, of any owner, has a reference under a prefix.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True when one does.</returns>
    public Task<bool> HasSitesOfPrefixAsync(string prefix, CancellationToken ct);

    /// <summary>One site.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The site.</returns>
    public Task<SiteInfo> GetSiteAsync(Guid siteId, CancellationToken ct);

    /// <summary>Sets the hosting account of a site: both environments, the preview and the live site, live in it.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="body">The account, its key and the preview domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetTargetAsync(Guid siteId, TargetBody body, CancellationToken ct);

    /// <summary>Sets up one environment in the site's hosting account with the database the host created for it.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <param name="body">The database; its password is handed on and never kept.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task PrepareAsync(Guid siteId, SiteEnvironment environment, PrepareBody body, CancellationToken ct);

    /// <summary>Issues a short-lived, single-use link that opens the site's private preview.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link and its expiry.</returns>
    public Task<PreviewLinkInfo> IssuePreviewLinkAsync(Guid siteId, CancellationToken ct);

    /// <summary>Issues a link that signs the owner in to the admin of the live site or of its private preview.</summary>
    /// <param name="siteId">The site's id in the site service.</param>
    /// <param name="email">The address the owner is signed in with.</param>
    /// <param name="frameOrigin">The one origin that may frame the admin this link opens, or null for a link opened in a tab.</param>
    /// <param name="environment">The preview or the live site, whose admin the link opens; its host is in the answered address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link and its expiry.</returns>
    /// <exception cref="UpstreamException">The site service refused (409 before the first publish), failed or did not answer in time.</exception>
    public Task<PreviewLinkInfo> IssueAdminLinkAsync(Guid siteId, string email, string? frameOrigin, SiteEnvironment environment, CancellationToken ct);

    /// <summary>
    /// Sets the one origin allowed to frame the site's private preview; the site service applies it to the preview at once.
    /// </summary>
    /// <param name="siteId">Site.</param>
    /// <param name="origin">The origin, <c>https://host[:port]</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetPreviewFrameOriginAsync(Guid siteId, string origin, CancellationToken ct);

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

    /// <summary>The fields of a version a customer may select on the preview, read from that version's own commit.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The elements, or null when the site service does not know that version (404).</returns>
    public Task<IReadOnlyList<ElementInfo>?> ListElementsAsync(Guid siteId, int number, CancellationToken ct);

    /// <summary>
    /// Confines the versions committed from now on to elements selected on a version: the site service fails the check of any
    /// version that differs from that one outside them, so it is never built.
    /// </summary>
    /// <param name="siteId">Site.</param>
    /// <param name="baseVersion">The version the selection was made on.</param>
    /// <param name="paths">The selected element ids, each one known to that version.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetEditScopeAsync(Guid siteId, int baseVersion, IReadOnlyList<string> paths, CancellationToken ct);

    /// <summary>Ends the confinement of a site's edits; versions committed under it stay confined.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ClearEditScopeAsync(Guid siteId, CancellationToken ct);

    /// <summary>Puts the release that was live on the preview before the current one back.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="expectedVersion">The version the caller means to undo; another one live refuses the rollback.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> RollbackPreviewAsync(Guid siteId, int expectedVersion, CancellationToken ct);

    /// <summary>Puts a built version on the preview, whichever it is; the live site is not touched.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> DeployPreviewAsync(Guid siteId, int number, CancellationToken ct);

    /// <summary>Puts the release that was live before the current one back on the live site, with no database restore.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="expectedVersion">The version the caller means to undo; another one live refuses the rollback.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> RollbackProdAsync(Guid siteId, int expectedVersion, CancellationToken ct);

    /// <summary>The newest deployment of an environment, or null before the first.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="environment">The preview or the live site (prod).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The deployment, or null.</returns>
    public Task<DeploymentInfo?> LatestDeploymentAsync(Guid siteId, SiteEnvironment environment, CancellationToken ct);

    /// <summary>Publishes a version to prod.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The running deployment.</returns>
    public Task<DeploymentInfo> PublishAsync(Guid siteId, int number, CancellationToken ct);

    /// <summary>Removes a version the site no longer needs; its commit stays in the history.</summary>
    /// <param name="siteId">Site.</param>
    /// <param name="number">Version number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task RemoveVersionAsync(Guid siteId, int number, CancellationToken ct);
}
