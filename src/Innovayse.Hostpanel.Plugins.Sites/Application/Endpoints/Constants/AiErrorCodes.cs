namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The AI service error codes the chat answers with its own sentence.</summary>
internal static class AiErrorCodes
{
    /// <summary>The owner is out of credits.</summary>
    public const string BudgetExceeded = UpstreamCodes.BudgetExceeded;

    /// <summary>The AI key the plugin sent is missing: the service has no key for the call.</summary>
    public const string AiKeyMissing = "AI_KEY_MISSING";

    /// <summary>The AI key the plugin sent is not a key the AI service issued.</summary>
    public const string AiKeyInvalid = "AI_KEY_INVALID";

    /// <summary>The AI key the plugin sent was revoked by its owner.</summary>
    public const string AiKeyRevoked = "AI_KEY_REVOKED";

    /// <summary>The AI key the plugin sent has expired.</summary>
    public const string AiKeyExpired = "AI_KEY_EXPIRED";

    /// <summary>The owner's sites are paused.</summary>
    public const string SitesOwnerPaused = "SITES_OWNER_PAUSED";

    /// <summary>The AI's rate limit was reached.</summary>
    public const string AiRateLimited = "AI_RATE_LIMITED";

    /// <summary>The owner's quota was reached.</summary>
    public const string QuotaExceeded = "QUOTA_EXCEEDED";

    /// <summary>Another turn of the owner is running.</summary>
    public const string ConcurrencyLimited = "CONCURRENCY_LIMITED";

    /// <summary>The AI is unavailable.</summary>
    public const string AiUnavailable = "AI_UNAVAILABLE";

    /// <summary>The AI took too long.</summary>
    public const string AiTimeout = "AI_TIMEOUT";

    /// <summary>The AI repeated a tool in a loop; the next message starts a new conversation.</summary>
    public const string AiToolLoop = "AI_TOOL_LOOP";

    /// <summary>A provider credential or model id is wrong (our setup).</summary>
    public const string AiProviderMisconfigured = "AI_PROVIDER_MISCONFIGURED";

    /// <summary>A tier has no route (our setup).</summary>
    public const string AiTierNotRoutable = "AI_TIER_NOT_ROUTABLE";

    /// <summary>A tier does not exist (our setup).</summary>
    public const string AiTierNotFound = "AI_TIER_NOT_FOUND";

    /// <summary>The product is unknown to the AI (our setup).</summary>
    public const string AiProductNotFound = "AI_PRODUCT_NOT_FOUND";

    /// <summary>The AI refused the plugin's key (our setup).</summary>
    public const string Http401 = "HTTP_401";

    /// <summary>The AI forbade the plugin's key (our setup).</summary>
    public const string Http403 = "HTTP_403";
}
