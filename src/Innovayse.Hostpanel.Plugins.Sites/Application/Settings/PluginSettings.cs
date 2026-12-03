using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Settings;

/// <summary>
/// The plugin's settings, typed, as the admin entered them in the host (keys <c>integration:innovayse-sites:{field}</c>;
/// the keys are <c>secret</c> settings the host stores encrypted). The optional AI key (<c>creditsAiKey</c>) is carried by the AI service endpoint only.
/// A value is checked here, once, and a bad one is reported by its field name only, so no key ever reaches a status line, a reply or a log.
/// </summary>
/// <param name="SitesApi">The site service, with the Owner key.</param>
/// <param name="AiApi">The AI service, with the Sites service key.</param>
/// <param name="OwnerPrefix">The owner reference prefix.</param>
/// <param name="CreditsProductIds">The AI credits products (besides the SKU).</param>
/// <param name="CreditsSku">The AI credits SKU, lowercased.</param>
/// <param name="OrderUrl">The storefront page that sells the hosting and credits products, or null.</param>
/// <param name="Nameservers">The name servers shown for the domain.</param>
/// <param name="StartCredits">
/// The one-time credits a product gives its client on its first paid invoice (<c>startCredits</c>, <c>productId:credits</c> pairs).
/// </param>
/// <param name="PreviewPort">The port the live address carries (a dev hosting stand-in that does not serve on 80/443), or null for none.</param>
/// <param name="ClientPortalUrl">
/// The host's client portal address, whose https origin alone may frame the private preview; null leaves the site service's value as it is.
/// </param>
internal sealed record PluginSettings(
    UpstreamEndpoint SitesApi,
    UpstreamEndpoint AiApi,
    string OwnerPrefix,
    IReadOnlySet<int> CreditsProductIds,
    string CreditsSku,
    Uri? OrderUrl,
    IReadOnlyList<string> Nameservers,
    IReadOnlyDictionary<int, long> StartCredits,
    int? PreviewPort = null,
    Uri? ClientPortalUrl = null)
{
    /// <summary>The plugin id the host keys the settings under.</summary>
    public const string PluginId = "innovayse-sites";

    /// <summary>The SKU of the AI credits product when none is set.</summary>
    public const string DefaultCreditsSku = "isites.credits";

    /// <summary>The upstream call limit when none is set, in seconds.</summary>
    public const int DefaultTimeoutSeconds = 20;

    /// <summary>The longest upstream call limit accepted, in seconds.</summary>
    public const int MaxTimeoutSeconds = 120;

    /// <summary>The longest AI key accepted, in characters; a longer value is not a key.</summary>
    public const int MaxAiKeyLength = 512;

    /// <summary>Describes the settings without any key.</summary>
    /// <returns>The addresses and the prefix.</returns>
    public override string ToString() =>
        $"sites {SitesApi}, ai {AiApi}, prefix {OwnerPrefix}";
}
