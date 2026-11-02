namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>The ids of the routes the manifest declares; <c>PackageManifestTests</c> keeps the two lists equal.</summary>
internal static class RouteIds
{
    /// <summary>The site of a hosting service, as the client sees it.</summary>
    public const string SiteGet = "site.get";

    /// <summary>Creates the site of a hosting service.</summary>
    public const string SiteCreate = "site.create";

    /// <summary>The site's versions.</summary>
    public const string SiteVersions = "site.versions";

    /// <summary>Publishes the version live on stage to prod.</summary>
    public const string SitePublish = "site.publish";

    /// <summary>The client's AI credits, read for a service tab.</summary>
    public const string SiteCredits = "site.credits";

    /// <summary>Sends a chat message and streams the answer.</summary>
    public const string ChatSend = "chat.send";

    /// <summary>The chat history kept for a service.</summary>
    public const string ChatHistory = "chat.history";

    /// <summary>Starts a new conversation.</summary>
    public const string ChatReset = "chat.reset";

    /// <summary>The client's credits and sites, for the dashboard card.</summary>
    public const string DashboardCredits = "dashboard.credits";

    /// <summary>The admin overview: connection, products, version.</summary>
    public const string AdminOverview = "admin.overview";

    /// <summary>The site of one service, for the admin service panel.</summary>
    public const string AdminService = "admin.service";
}
