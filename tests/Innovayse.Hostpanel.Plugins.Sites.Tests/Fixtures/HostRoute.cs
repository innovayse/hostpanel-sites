using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>A declared route as the host matches it: area, method and template.</summary>
/// <param name="Area">The panel.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Template">The declared template, handed to the plugin in <c>PluginCall.Route</c>.</param>
public sealed record HostRoute(PluginArea Area, PluginRouteMethod Method, string Template)
{
    /// <inheritdoc />
    public override string ToString() => $"{Area} {Method} {Template}";
}
