namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The error codes of the site service and the AI service the routes answer with their own sentence.</summary>
internal static class UpstreamCodes
{
    /// <summary>The site service: the slug is taken.</summary>
    public const string SiteSlugExists = "SITE_SLUG_EXISTS";

    /// <summary>The site service: the hosting account already serves another site.</summary>
    public const string HostingTargetShared = "HOSTING_TARGET_SHARED_CONFLICT";

    /// <summary>The site service: a deployment of the site is running.</summary>
    public const string DeploymentInProgress = "DEPLOYMENT_IN_PROGRESS_CONFLICT";

    /// <summary>The site service: the version needs a publish rule approved first.</summary>
    public const string PublishRuleRequired = "PUBLISH_RULE_REQUIRED_CONFLICT";

    /// <summary>The site service: the version asked for is not the one live on the preview now.</summary>
    public const string PublishPreviewNotVerified = "PUBLISH_PREVIEW_NOT_VERIFIED_CONFLICT";

    /// <summary>The site service: no version of the site has the number asked for.</summary>
    public const string VersionNotFound = "VERSION_NOT_FOUND";

    /// <summary>The site service: the version is live, on the preview, a rollback target, the newest or the edit base.</summary>
    public const string VersionInUse = "VERSION_IN_USE_CONFLICT";

    /// <summary>The site service: the version a rollback was asked to undo is no longer live.</summary>
    public const string RollbackVersionMoved = "ROLLBACK_VERSION_MOVED_CONFLICT";

    /// <summary>The site service: the site's code moved past the version a selection was made on.</summary>
    public const string EditScopeBaseMoved = "EDIT_SCOPE_BASE_MOVED_CONFLICT";

    /// <summary>The site service: a selection names an element the version does not hold.</summary>
    public const string EditScopeInvalid = "EDIT_SCOPE_VALIDATION_FAILED";

    /// <summary>The AI service: the conversation is gone.</summary>
    public const string ConversationNotFound = "CONVERSATION_NOT_FOUND";

    /// <summary>The AI service: the owner is out of credits.</summary>
    public const string BudgetExceeded = "BUDGET_EXCEEDED";

    /// <summary>The site service: the site has no hosting account or no preview domain yet, so no preview link can be issued.</summary>
    public const string PreviewNotConfigured = "PREVIEW_NOT_CONFIGURED_CONFLICT";

    /// <summary>The site service: nothing is published yet, so there is no live admin to open.</summary>
    public const string SiteNotLive = "SITE_NOT_LIVE_CONFLICT";

    /// <summary>The site service: the site is an imported application, which has its own admin or none.</summary>
    public const string SiteAdminUnsupported = "SITE_ADMIN_UNSUPPORTED_CONFLICT";

    /// <summary>The site service or the AI service: the owner is not on the launch allow-list, so a retry never helps.</summary>
    public const string LaunchAccessForbidden = "LAUNCH_ACCESS_FORBIDDEN";

    /// <summary>The site service: the owner is already on the launch allow-list.</summary>
    public const string AllowedOwnerExists = "ALLOWED_OWNER_EXISTS";

    /// <summary>The site service: the owner is not on the launch allow-list, so there is nothing to remove.</summary>
    public const string AllowedOwnerNotFound = "ALLOWED_OWNER_NOT_FOUND";
}
