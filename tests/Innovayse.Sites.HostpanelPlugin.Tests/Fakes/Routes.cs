using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Endpoints;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

/// <summary>A declared route as the host matches it: area, method and template.</summary>
/// <param name="Area">The panel.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Template">The declared template, handed to the plugin in <c>PluginCall.Route</c>.</param>
public sealed record HostRoute(PluginArea Area, PluginRouteMethod Method, string Template)
{
    /// <inheritdoc />
    public override string ToString() => $"{Area} {Method} {Template}";
}

/// <summary>Every route of the manifest, as the tests call it.</summary>
public static class Routes
{
    public static readonly HostRoute SiteGet = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Site);

    public static readonly HostRoute SiteCreate = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Site);

    public static readonly HostRoute SiteVersions = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteVersions);

    public static readonly HostRoute SitePublish = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePublish);

    public static readonly HostRoute SiteCredits = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteCredits);

    public static readonly HostRoute ChatSend = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Chat);

    public static readonly HostRoute ChatHistory = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Chat);

    public static readonly HostRoute ChatReset = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.ChatReset);

    public static readonly HostRoute DashboardCredits = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.DashboardCredits);

    public static readonly HostRoute AdminOverview = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminOverview);

    public static readonly HostRoute AdminService = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService);
}
