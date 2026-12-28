namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>
/// The route templates the manifest declares in <c>api.client</c> and <c>api.admin</c>. The host matches a request by
/// area, method and template and hands the matched template back in <c>PluginCall.Route</c> exactly as declared, so each
/// constant equals its path in <c>plugin.json</c>.
/// </summary>
internal static class RouteTemplates
{
    /// <summary>The site of a live hosting service: GET reads it, POST creates it.</summary>
    public const string Site = "/services/{serviceId}/site";

    /// <summary>A page of the site's versions (GET).</summary>
    public const string SiteVersions = "/services/{serviceId}/site/versions";

    /// <summary>Issues the link that opens the private preview in a new tab (POST).</summary>
    public const string SitePreviewLink = "/services/{serviceId}/site/preview-link";

    /// <summary>Issues the link that signs the owner in to the admin of the live site (POST).</summary>
    public const string SiteAdminLink = "/services/{serviceId}/site/admin-link";

    /// <summary>Publishes the version live on the preview (POST).</summary>
    public const string SitePublish = "/services/{serviceId}/site/publish";

    /// <summary>Deploys the version that is live again, the same release, so the platform's deploy layer reaches it (POST).</summary>
    public const string SiteRedeploy = "/services/{serviceId}/site/redeploy";

    /// <summary>Moves the site to the domain its hosting service has now, after the domain was changed (POST).</summary>
    public const string SiteResync = "/services/{serviceId}/site/resync";

    /// <summary>Removes one version the owner no longer needs; the form confirms first.</summary>
    public const string SiteVersionRemove = "/services/{serviceId}/site/versions/remove";

    /// <summary>Puts any earlier version on the preview, so the owner can look at it and publish it (POST).</summary>
    public const string SiteVersionRestore = "/services/{serviceId}/site/versions/restore";

    /// <summary>The chat: POST sends a message as a stream, GET reads the history.</summary>
    public const string Chat = "/services/{serviceId}/site/chat";

    /// <summary>Starts a new conversation (POST).</summary>
    public const string ChatReset = "/services/{serviceId}/site/chat/reset";

    /// <summary>Whether the AI still works on the chat's last message.</summary>
    public const string ChatStatus = "/services/{serviceId}/site/chat/status";

    /// <summary>What the top of the builder reads (GET).</summary>
    public const string SiteState = "/services/{serviceId}/site/state";

    /// <summary>Puts the previous version back on the preview (POST).</summary>
    public const string SiteUndo = "/services/{serviceId}/site/undo";

    /// <summary>The address the builder's preview block frames (GET).</summary>
    public const string SitePreviewFrame = "/services/{serviceId}/site/preview-frame";

    /// <summary>The address the builder's preview block frames the live site's admin from (GET).</summary>
    public const string SiteAdminFrame = "/services/{serviceId}/site/admin-frame";

    /// <summary>The address the builder's preview block frames the private preview's admin from (GET).</summary>
    public const string SiteAdminPreviewFrame = "/services/{serviceId}/site/admin-preview-frame";

    /// <summary>Looks up the elements a reader selected on the preview (POST).</summary>
    public const string SiteSelection = "/services/{serviceId}/site/selection";

    /// <summary>The client's AI account: GET reads its state, POST connects or replaces its key.</summary>
    public const string AiAccount = "/ai-account";

    /// <summary>Forgets the client's AI key (POST).</summary>
    public const string AiAccountDisconnect = "/ai-account/disconnect";

    /// <summary>The client dashboard card (GET).</summary>
    public const string Dashboard = "/dashboard";

    /// <summary>The admin overview (GET, admin area).</summary>
    public const string AdminOverview = "/overview";

    /// <summary>The site panel of one service (GET, admin area).</summary>
    public const string AdminService = "/services/{serviceId}";

    /// <summary>Puts the live site of one service back to the version that was live before (POST, admin area).</summary>
    public const string AdminServiceRollback = "/services/{serviceId}/rollback";

    /// <summary>Opens the site builder for the client of one service (POST, admin area).</summary>
    public const string AdminServiceAccessAllow = "/services/{serviceId}/access/allow";

    /// <summary>Closes the site builder for the client of one service (POST, admin area).</summary>
    public const string AdminServiceAccessRemove = "/services/{serviceId}/access/remove";
}
