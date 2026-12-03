using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The caller's services as the site builder sees them, read once per call from the host: the route's service (only one
/// the host lists for the caller counts, so the route's service id is verified here), and whether an AI credits service is
/// active. Which products a site can be built on is the host's binding, never read here.
/// </summary>
/// <param name="Prod">The route's hosting service, or null when the host does not list it for the caller (answered as not found).</param>
/// <param name="HasActiveCredits">Whether an AI credits service of the caller is active.</param>
internal sealed record ServiceSnapshot(PluginClientService? Prod, bool HasActiveCredits)
{
    /// <summary>Gets the snapshot of a call that reads no services: an admin call, whose host lists nothing of the client.</summary>
    public static ServiceSnapshot Unlisted { get; } = new(null, false);

    /// <summary>Gets a value indicating whether the hosting service runs; a suspended one gets no AI and no publish.</summary>
    public bool ProdIsActive => Prod is { Status: PluginServiceStatus.Active };
}
