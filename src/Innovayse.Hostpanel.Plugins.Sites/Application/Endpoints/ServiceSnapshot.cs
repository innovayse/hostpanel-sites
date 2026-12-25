using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The route's service as the site builder sees it, read once per call from the host: only one the host lists for the
/// caller counts, so the route's service id is verified here. Which products a site can be built on is the host's binding,
/// never read here.
/// </summary>
/// <param name="Prod">The route's hosting service, or null when the host does not list it for the caller (answered as not found).</param>
internal sealed record ServiceSnapshot(PluginClientService? Prod)
{
    /// <summary>Gets the snapshot of a call that reads no services: an admin call, whose host lists nothing of the client.</summary>
    public static ServiceSnapshot Unlisted { get; } = new((PluginClientService?)null);

    /// <summary>Gets a value indicating whether the hosting service runs; a suspended one gets no AI and no publish.</summary>
    public bool ProdIsActive => Prod is { Status: PluginServiceStatus.Active };

    /// <summary>Reads the caller's services.</summary>
    /// <param name="host">The host API of the call, bound to the call's client.</param>
    /// <param name="serviceId">The route's service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshot.</returns>
    public static async Task<ServiceSnapshot> ReadAsync(IPluginHostApi host, int serviceId, CancellationToken ct) =>
        new((await host.ListServicesAsync(ct)).FirstOrDefault(service => service.Id == serviceId));
}
