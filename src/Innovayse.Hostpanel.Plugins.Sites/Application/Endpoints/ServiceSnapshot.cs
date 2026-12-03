using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The caller's services as the site builder sees them, read once per call from the host: the route's live hosting
/// service (only one the host lists for the caller, with a product in <c>prodProductIds</c>, counts, so the route's
/// service id is verified here), and whether an AI credits service is active.
/// </summary>
/// <param name="Prod">The route's live hosting service, or null when it is not one (answered as not found).</param>
/// <param name="HasActiveCredits">Whether an AI credits service of the caller is active.</param>
/// <param name="IsCallers">Whether the host lists the route's service for the caller at all, whatever its product.</param>
internal sealed record ServiceSnapshot(PluginClientService? Prod, bool HasActiveCredits, bool IsCallers)
{
    /// <summary>Gets a value indicating whether the live hosting service runs; a suspended one gets no AI and no publish.</summary>
    public bool ProdIsActive => Prod is { Status: PluginServiceStatus.Active };
}
