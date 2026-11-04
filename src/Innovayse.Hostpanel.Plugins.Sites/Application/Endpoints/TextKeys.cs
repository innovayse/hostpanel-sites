namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The keys of the <see cref="Texts"/> sentences the admin and chat routes answer with.</summary>
internal static class TextKeys
{
    /// <summary>The admin overview's line saying both keys are configured, never the keys themselves.</summary>
    public const string AdminKeysConfigured = "admin.keysConfigured";

    /// <summary>
    /// The admin overview's products line: <c>{0}</c> live, <c>{1}</c> stage and <c>{2}</c> credits product ids, <c>{3}</c> the
    /// credits SKU.
    /// </summary>
    public const string AdminProducts = "admin.products";

    /// <summary>The plugin version shown when the assembly carries no informational version.</summary>
    public const string AdminVersionUnknown = "admin.versionUnknown";

    /// <summary>The admin service panel's notice when the host binds no client to the call.</summary>
    public const string AdminServiceUnbound = "admin.serviceUnbound";

    /// <summary>A chat message that is missing, empty or longer than the limit; takes the limit as <c>{0}</c>.</summary>
    public const string ChatBadMessage = "chat.badMessage";

    /// <summary>The hosting is suspended, so the site builder is unavailable.</summary>
    public const string SiteSuspended = "site.suspended";

    /// <summary>A chat message for a service that has no site yet.</summary>
    public const string ChatNoSite = "chat.noSite";

    /// <summary>The caller has no active AI credits; takes the order address as <c>{0}</c>.</summary>
    public const string ChatOrderCredits = "chat.orderCredits";

    /// <summary>The conversation was reset.</summary>
    public const string ChatReset = "chat.reset";

    /// <summary>The text of the stage preview link a chat turn offers.</summary>
    public const string ChatOpenPreview = "chat.openPreview";

    /// <summary>The AI is reading the site.</summary>
    public const string ToolReading = "tool.reading";

    /// <summary>The AI is writing the site's files.</summary>
    public const string ToolWriting = "tool.writing";

    /// <summary>The AI is saving a version.</summary>
    public const string ToolSaving = "tool.saving";

    /// <summary>The AI is checking a version.</summary>
    public const string ToolChecking = "tool.checking";

    /// <summary>The AI is putting a version on the stage address.</summary>
    public const string ToolDeploying = "tool.deploying";

    /// <summary>The AI is working on the site, for a tool with no friendly name.</summary>
    public const string ToolWorking = "tool.working";

    /// <summary>A step of the AI failed.</summary>
    public const string ToolFailed = "tool.failed";

    /// <summary>The next message starts a new conversation.</summary>
    public const string ChatNewConversationNext = "chat.newConversationNext";

    /// <summary>The credits left after a turn; takes the whole credits as <c>{0}</c>.</summary>
    public const string ChatCreditsLeft = "chat.creditsLeft";

    /// <summary>The owner is out of credits.</summary>
    public const string ChatNoCredits = "chat.noCredits";

    /// <summary>The owner's sites are paused.</summary>
    public const string ChatPaused = "chat.paused";

    /// <summary>Too many messages; try again shortly.</summary>
    public const string ChatRateLimited = "chat.rateLimited";

    /// <summary>One turn at a time.</summary>
    public const string ChatOneAtATime = "chat.oneAtATime";

    /// <summary>The AI is unavailable.</summary>
    public const string ChatUnavailable = "chat.unavailable";

    /// <summary>The AI took too long.</summary>
    public const string ChatTimeout = "chat.timeout";

    /// <summary>A problem on our side that we are fixing.</summary>
    public const string ChatAdminIssue = "chat.adminIssue";

    /// <summary>The turn failed.</summary>
    public const string ChatFailed = "chat.failed";
}
