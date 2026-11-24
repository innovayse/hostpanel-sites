using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The site of a live hosting service, as the plugin keeps it.</summary>
/// <param name="SiteId">The site in the site service, or <see cref="Guid.Empty"/> before it exists.</param>
/// <param name="ProdKeyId">
/// The SSH key the host issued on the hosting account, or null. Recorded as soon as the host issued it, before it is handed
/// to the site service, so a key whose binding and revoke both failed is revoked by the next attempt.
/// </param>
/// <param name="State">How far the creation got.</param>
/// <param name="CreatedAt">When the creation began.</param>
/// <param name="LivePhpCli">The PHP command line the host reported for the live website, or null (none reported, or a record from before it was kept).</param>
/// <param name="PreviewPhpCli">The PHP command line the host reported for the preview's website, or null.</param>
internal sealed record SiteRecord(Guid SiteId, Guid? ProdKeyId, SiteState State, DateTimeOffset CreatedAt, string? LivePhpCli = null, string? PreviewPhpCli = null);
