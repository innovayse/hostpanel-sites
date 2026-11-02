using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Settings;

namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>
/// The caller's services as the site builder sees them, read once per call from the host: the route's live hosting
/// service (only a product in <c>prodProductIds</c> counts; the host checked it is the caller's, not its product), the
/// stage accounts, and whether an AI credits service is active.
/// </summary>
/// <param name="Prod">The route's live hosting service, or null when it is not one (answered as not found).</param>
/// <param name="Stages">The caller's stage hosting services.</param>
/// <param name="HasActiveCredits">Whether an AI credits service of the caller is active.</param>
internal sealed record ServiceSnapshot(PluginClientService? Prod, IReadOnlyList<PluginClientService> Stages, bool HasActiveCredits)
{
    /// <summary>The host's status name of a service that runs.</summary>
    public const string Active = "Active";

    /// <summary>Gets a value indicating whether the live hosting service runs; a suspended one gets no AI and no publish.</summary>
    public bool ProdIsActive => Prod is { Status: Active };

    /// <summary>The stage account this live service may use: one already bound to it, else an active one bound to none.</summary>
    /// <param name="links">The plugin's records.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stage service, or null when the caller has none free.</returns>
    public async Task<PluginClientService?> FreeStageAsync(SiteLinks links, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(links);
        PluginClientService? free = null;
        foreach (var stage in Stages.Where(stage => stage.Status == Active).OrderBy(stage => stage.Id))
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

/// <summary>Reads a <see cref="ServiceSnapshot"/> by the product ids in the settings.</summary>
/// <param name="settings">The settings.</param>
internal sealed class ServiceRoles(PluginSettings settings)
{
    /// <summary>Reads the caller's services.</summary>
    /// <param name="host">The host API of the call, or null (an admin call without a client).</param>
    /// <param name="serviceId">The route's service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshot; empty without host data.</returns>
    public async Task<ServiceSnapshot> ReadAsync(IPluginHostApi? host, int serviceId, CancellationToken ct)
    {
        if (host is null)
        {
            return new ServiceSnapshot(null, [], false);
        }

        var services = await host.GetServicesAsync(ct);
        return new ServiceSnapshot(
            services.FirstOrDefault(service => service.Id == serviceId && settings.ProdProductIds.Contains(service.ProductId)),
            services.Where(service => settings.StageProductIds.Contains(service.ProductId)).ToList(),
            services.Any(service => settings.CreditsProductIds.Contains(service.ProductId) && service.Status == ServiceSnapshot.Active));
    }
}
