using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>Every route of the manifest, as the tests call it.</summary>
public static class HostRoutes
{
    /// <summary>Reads the site of a service.</summary>
    public static readonly HostRoute SiteGet = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Site);

    /// <summary>Creates the site of a service.</summary>
    public static readonly HostRoute SiteCreate = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Site);

    /// <summary>Reads a page of the site's versions.</summary>
    public static readonly HostRoute SiteVersions = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteVersions);

    /// <summary>Publishes the version live on the preview to the live site.</summary>
    public static readonly HostRoute SitePublish = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePublish);

    /// <summary>Deploys the version that is live again.</summary>
    public static readonly HostRoute SiteRedeploy = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteRedeploy);

    /// <summary>Moves the site to the hosting service's current domain.</summary>
    public static readonly HostRoute SiteResync = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteResync);

    /// <summary>The client's version removal.</summary>
    public static readonly HostRoute SiteVersionRemove = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteVersionRemove);

    /// <summary>Puts any earlier version on the preview.</summary>
    public static readonly HostRoute SiteVersionRestore = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteVersionRestore);

    /// <summary>Reads the top line of the builder.</summary>
    public static readonly HostRoute SiteState = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteState);

    /// <summary>Puts the previous version back on the preview.</summary>
    public static readonly HostRoute SiteUndo = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteUndo);

    /// <summary>Issues the link that opens the private preview.</summary>
    public static readonly HostRoute SitePreviewLink = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SitePreviewLink);

    /// <summary>Issues the link that opens the live site's admin.</summary>
    public static readonly HostRoute SiteAdminLink = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteAdminLink);

    /// <summary>The address the builder's preview block frames the live site's admin from.</summary>
    public static readonly HostRoute SiteAdminFrame = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteAdminFrame);

    /// <summary>The address the builder's preview block frames the private preview's admin from.</summary>
    public static readonly HostRoute SiteAdminPreviewFrame = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SiteAdminPreviewFrame);

    /// <summary>The address the builder's preview block frames.</summary>
    public static readonly HostRoute SitePreviewFrame = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.SitePreviewFrame);

    /// <summary>Looks up the elements selected on the preview.</summary>
    public static readonly HostRoute SiteSelection = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.SiteSelection);

    /// <summary>Sends a chat message; answers a stream.</summary>
    public static readonly HostRoute ChatSend = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.Chat);

    /// <summary>Reads the chat history.</summary>
    public static readonly HostRoute ChatHistory = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Chat);

    /// <summary>Starts a new conversation.</summary>
    public static readonly HostRoute ChatReset = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.ChatReset);

    /// <summary>Reads whether the AI still works on the last message.</summary>
    public static readonly HostRoute ChatStatus = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.ChatStatus);

    /// <summary>Reads the client's AI account connection.</summary>
    public static readonly HostRoute AiAccountGet = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.AiAccount);

    /// <summary>Connects or replaces the client's AI account key.</summary>
    public static readonly HostRoute AiAccountConnect = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.AiAccount);

    /// <summary>Removes the client's AI account key.</summary>
    public static readonly HostRoute AiAccountDisconnect = new(PluginArea.Client, PluginRouteMethod.Post, RouteTemplates.AiAccountDisconnect);

    /// <summary>Reads the client dashboard card.</summary>
    public static readonly HostRoute Dashboard = new(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.Dashboard);

    /// <summary>Reads the admin overview.</summary>
    public static readonly HostRoute AdminOverview = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminOverview);

    /// <summary>Reads the admin site panel of one service.</summary>
    public static readonly HostRoute AdminService = new(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.AdminService);

    /// <summary>Rolls the live site of one service back to the version live before.</summary>
    public static readonly HostRoute AdminServiceRollback = new(PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceRollback);

    /// <summary>Opens the site builder for the client of one service.</summary>
    public static readonly HostRoute AdminServiceAccessAllow = new(PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceAccessAllow);

    /// <summary>Closes the site builder for the client of one service.</summary>
    public static readonly HostRoute AdminServiceAccessRemove = new(PluginArea.Admin, PluginRouteMethod.Post, RouteTemplates.AdminServiceAccessRemove);
}
