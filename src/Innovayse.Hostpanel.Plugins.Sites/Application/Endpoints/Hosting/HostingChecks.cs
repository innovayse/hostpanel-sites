using System.Net;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>
/// The check that runs before the creation touches anything: the host must offer hosting access at all, and the service must
/// be able to issue SSH access, host websites and databases, and run a PHP version the sites need. Nothing is issued, created
/// or called upstream until it passes, so a hosting that cannot take the site fails with one sentence and leaves nothing behind.
/// </summary>
internal static class HostingChecks
{
    /// <summary>Reads what the hosting of the route's service can do.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plan, or the sentence that ends the call.</returns>
    /// <exception cref="PluginHostAccessException">The host refused to say; the caller maps it with <see cref="HostAccessProblems"/>.</exception>
    public static async Task<HostingRead> ReadAsync(RouteContext route, CancellationToken ct)
    {
        // A host without the hosting capability is an older one, not an error: the type test is the documented check.
        if (route.Call.Host is not IPluginHostHostingApi host)
        {
            return HostingRead.Refused(route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoHosting));
        }

        var capabilities = await host.GetHostingCapabilitiesAsync(route.ServiceId, ct);
        if (!capabilities.Ssh || !capabilities.Websites || !capabilities.Databases)
        {
            return HostingRead.Refused(route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoHosting));
        }

        return PhpVersions.Highest(capabilities.PhpVersions) is { } php
            ? HostingRead.Offered(new HostingPlan(host, php, capabilities.SharedZones))
            : HostingRead.Refused(route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoPhp, PhpVersions.MinimumText));
    }
}
