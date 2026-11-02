using System.Globalization;
using Innovayse.Sites.HostpanelPlugin.Owners;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Sites.HostpanelPlugin.Settings;

/// <summary>The outcome of reading the settings: the settings, or the first field that is missing or wrong.</summary>
/// <param name="Settings">The settings, or null.</param>
/// <param name="InvalidField">The field at fault, or null.</param>
internal sealed record SettingsRead(PluginSettings? Settings, string? InvalidField)
{
    /// <summary>Names the field at fault, never its value.</summary>
    /// <returns>A short description.</returns>
    public override string ToString() => InvalidField is null ? "settings valid" : $"setting '{InvalidField}' is missing or invalid";
}

/// <summary>
/// The plugin's settings, typed, as the admin entered them in the host (keys <c>integration:innovayse-sites:{field}</c>;
/// the two keys are <c>secret</c> settings the host stores encrypted). A value is checked here, once, and a bad one is
/// reported by its field name only, so no key ever reaches a status line, a reply or a log.
/// </summary>
/// <param name="SitesApi">innovayse-sites, with the Owner key.</param>
/// <param name="AiApi">innovayse-ai, with the Sites service key.</param>
/// <param name="OwnerPrefix">The owner reference prefix.</param>
/// <param name="ProdProductIds">The live hosting products.</param>
/// <param name="StageProductIds">The stage hosting products.</param>
/// <param name="CreditsProductIds">The AI credits products (besides the SKU).</param>
/// <param name="CreditsSku">The AI credits SKU, lowercased.</param>
/// <param name="OrderUrl">The storefront page that sells the three products, or null.</param>
/// <param name="Nameservers">The name servers shown for the domain.</param>
/// <param name="BoundProductIds">
/// The host's <c>bound_products</c>: the products the service widgets show on and the host issues SSH access for. It
/// holds every live and stage product, or a site could never be deployed.
/// </param>
/// <param name="PreviewPort">The port the preview links carry (a dev hosting stand-in that does not serve on 80/443), or null for none.</param>
internal sealed record PluginSettings(
    UpstreamEndpoint SitesApi,
    UpstreamEndpoint AiApi,
    string OwnerPrefix,
    IReadOnlySet<int> ProdProductIds,
    IReadOnlySet<int> StageProductIds,
    IReadOnlySet<int> CreditsProductIds,
    string CreditsSku,
    Uri? OrderUrl,
    IReadOnlyList<string> Nameservers,
    IReadOnlySet<int> BoundProductIds,
    int? PreviewPort = null)
{
    /// <summary>The plugin id the host keys the settings under.</summary>
    public const string PluginId = "innovayse-sites";

    /// <summary>The SKU of the AI credits product when none is set.</summary>
    public const string DefaultCreditsSku = "isites.credits";

    /// <summary>The host's own field for the products a plugin is bound to (comma-separated product ids).</summary>
    public const string BoundProductsField = "bound_products";

    /// <summary>The upstream call limit when none is set, in seconds.</summary>
    public const int DefaultTimeoutSeconds = 20;

    /// <summary>The longest upstream call limit accepted, in seconds.</summary>
    public const int MaxTimeoutSeconds = 120;

    /// <summary>Reads and checks the settings.</summary>
    /// <param name="configuration">The configuration the host built for the plugin.</param>
    /// <returns>The settings, or the first field at fault.</returns>
    public static SettingsRead Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string? Value(string field) => configuration[$"integration:{PluginId}:{field}"]?.Trim();
        SettingsRead Invalid(string field) => new(null, field);

        if (ServiceUrl(Value("sitesApiBaseUrl")) is not { } sitesUrl)
        {
            return Invalid("sitesApiBaseUrl");
        }

        if (Value("sitesApiKey") is not { Length: > 0 } sitesKey)
        {
            return Invalid("sitesApiKey");
        }

        if (ServiceUrl(Value("aiApiBaseUrl")) is not { } aiUrl)
        {
            return Invalid("aiApiBaseUrl");
        }

        if (Value("aiServiceKey") is not { Length: > 0 } aiKey)
        {
            return Invalid("aiServiceKey");
        }

        var prefix = Value("ownerPrefix");
        if (!OwnerRef.IsValidPrefix(prefix))
        {
            return Invalid("ownerPrefix");
        }

        if (Ids(Value("prodProductIds"), required: true) is not { } prod)
        {
            return Invalid("prodProductIds");
        }

        if (Ids(Value("stageProductIds"), required: true) is not { } stage)
        {
            return Invalid("stageProductIds");
        }

        // Read by the host as well (slots and SSH access); declared here so the admin can set it in the plugin's settings.
        if (Ids(Value(BoundProductsField), required: true) is not { } bound || !bound.IsSupersetOf(prod) || !bound.IsSupersetOf(stage))
        {
            return Invalid(BoundProductsField);
        }

        if (Ids(Value("creditsProductIds"), required: false) is not { } credits)
        {
            return Invalid("creditsProductIds");
        }

        Uri? orderUrl = null;
        if (Value("orderUrl") is { Length: > 0 } order
            && (!Uri.TryCreate(order, UriKind.Absolute, out orderUrl) || orderUrl.Scheme is not ("https" or "http")))
        {
            return Invalid("orderUrl");
        }

        var seconds = DefaultTimeoutSeconds;
        if (Value("upstreamTimeoutSeconds") is { Length: > 0 } timeout
            && (!int.TryParse(timeout, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) || seconds is < 1 or > MaxTimeoutSeconds))
        {
            return Invalid("upstreamTimeoutSeconds");
        }

        int? previewPort = null;
        if (Value("previewPort") is { Length: > 0 } port)
        {
            if (!int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed is < 1 or > 65_535)
            {
                return Invalid("previewPort");
            }

            previewPort = parsed;
        }

        var nameservers = (Value("nameservers") ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var limit = TimeSpan.FromSeconds(seconds);
        var sku = Value("creditsSku") is { Length: > 0 } configured ? configured.ToLowerInvariant() : DefaultCreditsSku;

        return new SettingsRead(
            new PluginSettings(
                new UpstreamEndpoint(sitesUrl, sitesKey, limit),
                new UpstreamEndpoint(aiUrl, aiKey, limit),
                prefix!,
                prod,
                stage,
                credits,
                sku,
                orderUrl,
                nameservers,
                bound,
                previewPort),
            null);
    }

    /// <summary>Describes the settings without either key.</summary>
    /// <returns>The addresses, prefix and product ids.</returns>
    public override string ToString() =>
        $"sites {SitesApi}, ai {AiApi}, prefix {OwnerPrefix}, prod [{string.Join(',', ProdProductIds)}], stage [{string.Join(',', StageProductIds)}]";

    /// <summary>
    /// A service address: https anywhere, or plain http to a container name or a <c>.local</c>/<c>localhost</c> host,
    /// where the call never leaves the machine or its private network.
    /// </summary>
    /// <param name="value">The setting.</param>
    /// <returns>The address, or null when it is not acceptable.</returns>
    private static Uri? ServiceUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url))
        {
            return null;
        }

        var host = url.IdnHost;
        var local = !host.Contains('.', StringComparison.Ordinal)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".test", StringComparison.OrdinalIgnoreCase);
        return url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && local) ? url : null;
    }

    /// <summary>A comma-separated list of positive product ids.</summary>
    /// <param name="value">The setting.</param>
    /// <param name="required">Whether an empty list is refused.</param>
    /// <returns>The ids, or null when an item is not one or a required list is empty.</returns>
    private static HashSet<int>? Ids(string? value, bool required)
    {
        var ids = new HashSet<int>();
        foreach (var item in (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            {
                return null;
            }

            ids.Add(id);
        }

        return required && ids.Count == 0 ? null : ids;
    }
}
