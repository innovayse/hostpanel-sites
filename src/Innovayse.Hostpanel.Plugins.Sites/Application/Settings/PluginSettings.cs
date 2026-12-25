using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Settings;

/// <summary>
/// The plugin's settings, typed, as the host hands them over (keys <c>integration:innovayse-sites:{field}</c>; the keys
/// are <c>secret</c> settings the host stores encrypted). The service addresses, the owner prefix and the AI account
/// address are not on the settings page: each has a built-in default, and a value stored earlier or set in the host's
/// configuration wins over it. The plugin holds no key of the AI service: each client connects their own. A value is
/// checked once, and a bad one is reported by its field name only, so no key ever reaches a status line, a reply or a log.
/// </summary>
/// <param name="SitesApi">The site service, with the Owner key.</param>
/// <param name="AiApi">The AI service, without a key.</param>
/// <param name="OwnerPrefix">The owner reference prefix.</param>
/// <param name="AiAccountUrl">The https address of the AI account where clients create their keys and buy credits.</param>
/// <param name="Nameservers">The name servers shown for the domain.</param>
/// <param name="PreviewPort">The port the live address carries (a dev hosting stand-in that does not serve on 80/443), or null for none.</param>
/// <param name="ClientPortalUrl">
/// The host's client portal address, whose https origin alone may frame the private preview; null leaves the site service's value as it is.
/// </param>
internal sealed record PluginSettings(
    UpstreamEndpoint SitesApi,
    UpstreamEndpoint AiApi,
    string OwnerPrefix,
    AiAccountAddress AiAccountUrl,
    IReadOnlyList<string> Nameservers,
    int? PreviewPort = null,
    Uri? ClientPortalUrl = null)
{
    /// <summary>The plugin id the host keys the settings under.</summary>
    public const string PluginId = "innovayse-sites";

    /// <summary>The site service address when none is set.</summary>
    public const string DefaultSitesApiBaseUrl = "http://sites-api:8080";

    /// <summary>The AI service address when none is set.</summary>
    public const string DefaultAiApiBaseUrl = "http://ai-api:5101";

    /// <summary>The owner reference prefix when none is set.</summary>
    public const string DefaultOwnerPrefix = "hp1";

    /// <summary>The AI account address when none is set.</summary>
    public const string DefaultAiAccountUrl = "https://sonik.innovayse.com";

    /// <summary>The upstream call limit when none is set, in seconds.</summary>
    public const int DefaultTimeoutSeconds = 20;

    /// <summary>The longest upstream call limit accepted, in seconds.</summary>
    public const int MaxTimeoutSeconds = 120;

    /// <summary>Describes the settings without any key.</summary>
    /// <returns>The addresses and the prefix.</returns>
    public override string ToString() =>
        $"sites {SitesApi}, ai {AiApi}, prefix {OwnerPrefix}";
}
