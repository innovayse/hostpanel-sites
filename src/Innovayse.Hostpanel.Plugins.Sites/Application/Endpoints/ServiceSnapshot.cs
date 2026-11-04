using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The caller's services as the site builder sees them, read once per call from the host: the route's live hosting
/// service (only one the host lists for the caller, with a product in <c>prodProductIds</c>, counts, so the route's
/// service id is verified here), the stage accounts, and whether an AI credits service is active.
/// </summary>
/// <param name="Prod">The route's live hosting service, or null when it is not one (answered as not found).</param>
/// <param name="Stages">The caller's stage hosting services.</param>
/// <param name="HasActiveCredits">Whether an AI credits service of the caller is active.</param>
internal sealed record ServiceSnapshot(PluginClientService? Prod, IReadOnlyList<PluginClientService> Stages, bool HasActiveCredits)
{
    /// <summary>Gets a value indicating whether the live hosting service runs; a suspended one gets no AI and no publish.</summary>
    public bool ProdIsActive => Prod is { Status: PluginServiceStatus.Active };

    /// <summary>The stage account this live service may use: one already bound to it, else an active one bound to none.</summary>
    /// <param name="links">The plugin's records.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stage service, or null when the caller has none free.</returns>
    public async Task<PluginClientService?> FreeStageAsync(SiteLinks links, CancellationToken ct)
    {
        PluginClientService? free = null;
        foreach (var stage in Stages.Where(stage => stage.Status == PluginServiceStatus.Active).OrderBy(stage => stage.Id))
        {
            var owner = await links.StageOwnerAsync(stage.Id, ct);
            if (owner == Prod?.Id)
            {
                return stage;
            }

            free ??= owner is null ? stage : null;
        }

        return free;
    }
}
