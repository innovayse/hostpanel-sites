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

    /// <summary>innovayse-ai: the conversation is gone.</summary>
    public const string ConversationNotFound = "CONVERSATION_NOT_FOUND";

    /// <summary>innovayse-ai: the owner is out of credits.</summary>
    public const string BudgetExceeded = "BUDGET_EXCEEDED";
}
