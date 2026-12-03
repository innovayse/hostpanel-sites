using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>
/// Whether the host binds a service's product to the plugin. The operator's binding is the host's alone: the host
/// issues hosting access only for a service of a bound product, so asking it what the service's hosting can do is the one
/// way to read the binding, with no second list of products in the plugin.
/// </summary>
internal static class SiteServiceBinding
{
    /// <summary>Asks the host whether a service of the caller can be built on.</summary>
    /// <param name="host">The host API of a client call.</param>
    /// <param name="serviceId">The caller's service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// True when the host grants hosting access for the service, or refuses it for another reason than the binding (the service
    /// is not active, the hosting server does not answer): the creation says which. False when the host refuses the access
    /// itself, does not know the service, or has no hosting capability at all (an older host).
    /// </returns>
    public static async Task<bool> IsBoundAsync(IPluginHostApi host, int serviceId, CancellationToken ct)
    {
        // A host without the hosting capability is an older one, not an error: the type test is the documented check.
        if (host is not IPluginHostHostingApi hosting)
        {
            return false;
        }

        try
        {
            await hosting.GetHostingCapabilitiesAsync(serviceId, ct);
            return true;
        }
        catch (PluginHostAccessException ex) when (ex.Failure is PluginHostAccessFailure.NotAllowed or PluginHostAccessFailure.NotFound)
        {
            return false;
        }
        catch (PluginHostAccessException)
        {
            return true;
        }
    }
}
