using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>Reads a <see cref="ServiceSnapshot"/> by the product ids in the settings.</summary>
internal sealed class ServiceRoles
{
    /// <summary>The settings that name the products.</summary>
    private readonly PluginSettings _settings;

    /// <summary>Initializes a new instance of the <see cref="ServiceRoles"/> class.</summary>
    /// <param name="settings">The settings.</param>
    public ServiceRoles(PluginSettings settings)
    {
        _settings = settings;
    }

    /// <summary>Reads the caller's services.</summary>
    /// <param name="host">The host API of the call, bound to the call's client.</param>
    /// <param name="serviceId">The route's service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshot.</returns>
    public async Task<ServiceSnapshot> ReadAsync(IPluginHostApi host, int serviceId, CancellationToken ct)
    {
        var services = await host.ListServicesAsync(ct);
        return new ServiceSnapshot(
            services.FirstOrDefault(service => service.Id == serviceId && _settings.ProdProductIds.Contains(service.ProductId)),
            services.Where(service => _settings.StageProductIds.Contains(service.ProductId)).ToList(),
            services.Any(service => _settings.CreditsProductIds.Contains(service.ProductId) && service.Status == PluginServiceStatus.Active));
    }
}
