namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The error codes of innovayse-sites and innovayse-ai the routes answer with their own sentence.</summary>
internal static class UpstreamCodes
{
    /// <summary>innovayse-sites: the slug is taken.</summary>
    public const string SiteSlugExists = "SITE_SLUG_EXISTS";

    /// <summary>innovayse-sites: the hosting account already serves another site.</summary>
    public const string HostingTargetShared = "HOSTING_TARGET_SHARED_CONFLICT";

    /// <summary>innovayse-sites: a deployment of the site is running.</summary>
    public const string DeploymentInProgress = "DEPLOYMENT_IN_PROGRESS_CONFLICT";

    /// <summary>innovayse-sites: the version needs a publish rule approved first.</summary>
    public const string PublishRuleRequired = "PUBLISH_RULE_REQUIRED_CONFLICT";

    /// <summary>innovayse-sites: the version asked for is not the one live on the preview now.</summary>
    public const string PublishStageNotVerified = "PUBLISH_STAGE_NOT_VERIFIED_CONFLICT";

    /// <summary>innovayse-sites: no version of the site has the number asked for.</summary>
    public const string VersionNotFound = "VERSION_NOT_FOUND";

    /// <summary>innovayse-sites: the version a rollback was asked to undo is no longer live.</summary>
    public const string RollbackVersionMoved = "ROLLBACK_VERSION_MOVED_CONFLICT";

    /// <summary>innovayse-ai: the conversation is gone.</summary>
    public const string ConversationNotFound = "CONVERSATION_NOT_FOUND";

    /// <summary>innovayse-ai: the owner is out of credits.</summary>
    public const string BudgetExceeded = "BUDGET_EXCEEDED";

    /// <summary>innovayse-sites: the site has no hosting account or no preview domain yet, so no preview link can be issued.</summary>
    public const string PreviewNotConfigured = "PREVIEW_NOT_CONFIGURED_CONFLICT";
}
