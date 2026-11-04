using Innovayse.SDK.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fakes;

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
    /// <summary>Reads the site of a service.</summary>
    public static readonly HostRoute SiteGet = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Site);

    /// <summary>Creates the site of a service.</summary>
    public static readonly HostRoute SiteCreate = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Site);

    /// <summary>Reads a page of the site's versions.</summary>
    public static readonly HostRoute SiteVersions = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteVersions);

    /// <summary>Publishes the version live on stage to prod.</summary>
    public static readonly HostRoute SitePublish = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePublish);

    /// <summary>Reads the caller's AI credits on the service tab.</summary>
    public static readonly HostRoute SiteCredits = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteCredits);

    /// <summary>Sends a chat message; answers a stream.</summary>
    public static readonly HostRoute ChatSend = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Chat);

    /// <summary>Reads the chat history.</summary>
    public static readonly HostRoute ChatHistory = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Chat);

    /// <summary>Starts a new conversation.</summary>
    public static readonly HostRoute ChatReset = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.ChatReset);

    /// <summary>Reads the client dashboard card.</summary>
    public static readonly HostRoute DashboardCredits = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.DashboardCredits);

    /// <summary>Reads the admin overview.</summary>
    public static readonly HostRoute AdminOverview = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminOverview);

    /// <summary>Reads the admin site panel of one service.</summary>
    public static readonly HostRoute AdminService = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService);
}
