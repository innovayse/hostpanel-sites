using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The site of a live hosting service, as the plugin keeps it.</summary>
/// <param name="SiteId">The innovayse-sites site, or <see cref="Guid.Empty"/> before it exists.</param>
/// <param name="StageServiceId">The stage hosting service bound to it.</param>
/// <param name="StageKeyId">
/// The SSH key the host issued on the stage account, or null. Recorded as soon as the host issued it, before it is handed
/// to innovayse-sites, so a key whose binding and revoke both failed is revoked by the next attempt.
/// </param>
/// <param name="ProdKeyId">The SSH key the host issued on the live account, or null; recorded like <paramref name="StageKeyId"/>.</param>
/// <param name="State">How far the creation got.</param>
/// <param name="CreatedAt">When the creation began.</param>
internal sealed record SiteRecord(Guid SiteId, int StageServiceId, Guid? StageKeyId, Guid? ProdKeyId, SiteState State, DateTimeOffset CreatedAt);
