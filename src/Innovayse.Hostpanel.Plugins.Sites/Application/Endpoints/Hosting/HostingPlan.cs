using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>What the host's hosting account can do for the site, checked before any step of the creation has a side effect.</summary>
/// <param name="Host">The host API, known to offer websites and databases.</param>
/// <param name="PhpVersion">The PHP version the websites run with, as the host names it.</param>
/// <param name="SharedZones">The shared zones the host reports; empty on an older host.</param>
internal sealed record HostingPlan(IPluginHostHostingApi Host, string PhpVersion, IReadOnlyCollection<string> SharedZones);
