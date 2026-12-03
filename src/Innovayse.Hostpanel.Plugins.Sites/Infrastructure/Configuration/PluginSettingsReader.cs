using System.Globalization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;

/// <summary>
/// Reads the plugin's settings from the configuration the host builds for it (keys
/// <c>integration:innovayse-sites:{field}</c>). A value is checked here, once, and a bad one is reported by its field
/// name only, so no key ever reaches a status line, a reply or a log.
/// </summary>
internal static class PluginSettingsReader
{
    /// <summary>Reads and checks the settings.</summary>
    /// <param name="configuration">The configuration the host built for the plugin.</param>
    /// <returns>The settings, or the first field at fault.</returns>
    public static SettingsRead Read(IConfiguration configuration)
    {
        string? Value(string field) => configuration[$"integration:{PluginSettings.PluginId}:{field}"]?.Trim();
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

        if (Value("aiServiceKey") is not { Length: > 0 } aiServiceKey)
        {
            return Invalid("aiServiceKey");
        }

        var creditsAiKey = Value("creditsAiKey") is { Length: > 0 } pasted ? pasted : null;
        if (creditsAiKey is not null && !IsHeaderSafeKey(creditsAiKey))
        {
            return Invalid("creditsAiKey");
        }

        var prefix = Value("ownerPrefix");
        if (!OwnerRef.IsValidPrefix(prefix))
        {
            return Invalid("ownerPrefix");
        }

        if (Ids(Value("creditsProductIds")) is not { } credits)
        {
            return Invalid("creditsProductIds");
        }

        if (StartCredits(Value("startCredits")) is not { } startCredits)
        {
            return Invalid("startCredits");
        }

        Uri? orderUrl = null;
        if (Value("orderUrl") is { Length: > 0 } order
            && (!Uri.TryCreate(order, UriKind.Absolute, out orderUrl) || orderUrl.Scheme is not ("https" or "http")))
        {
            return Invalid("orderUrl");
        }

        Uri? clientPortalUrl = null;
        if (Value("clientPortalUrl") is { Length: > 0 } portal
            && (!Uri.TryCreate(portal, UriKind.Absolute, out clientPortalUrl) || clientPortalUrl.Scheme is not ("https" or "http")))
        {
            return Invalid("clientPortalUrl");
        }

        var seconds = PluginSettings.DefaultTimeoutSeconds;
        if (Value("upstreamTimeoutSeconds") is { Length: > 0 } timeout
            && (!int.TryParse(timeout, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) || seconds is < 1 or > PluginSettings.MaxTimeoutSeconds))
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
        var sku = Value("creditsSku") is { Length: > 0 } configured ? configured.ToLowerInvariant() : PluginSettings.DefaultCreditsSku;

        return new SettingsRead(
            new PluginSettings(
                new UpstreamEndpoint(sitesUrl, sitesKey, limit),
                new UpstreamEndpoint(aiUrl, aiServiceKey, limit, creditsAiKey),
                prefix!,
                credits,
                sku,
                orderUrl,
                nameservers,
                startCredits,
                previewPort,
                clientPortalUrl),
            null);
    }

    /// <summary>
    /// Whether a pasted AI key can travel in a request header: visible ASCII only (no space, control character or
    /// non-ASCII letter, which a header cannot carry) and at most <see cref="PluginSettings.MaxAiKeyLength"/> characters.
    /// The key's own format belongs to the AI service, which refuses a wrong one; it is not judged here.
    /// </summary>
    /// <param name="key">The trimmed, non-empty key.</param>
    /// <returns>True when the key is acceptable.</returns>
    private static bool IsHeaderSafeKey(string key) =>
        key.Length <= PluginSettings.MaxAiKeyLength && key.All(c => c is >= '!' and <= '~');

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

    /// <summary>A comma-separated list of <c>productId:credits</c> pairs, both positive whole numbers, each product once.</summary>
    /// <param name="value">The setting.</param>
    /// <returns>The credits by product (empty when unset), or null when an item is not such a pair.</returns>
    private static Dictionary<int, long>? StartCredits(string? value)
    {
        var credits = new Dictionary<int, long>();
        foreach (var item in (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = item.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0
                || !credits.TryAdd(id, amount))
            {
                return null;
            }
        }

        return credits;
    }

    /// <summary>A comma-separated list of positive product ids.</summary>
    /// <param name="value">The setting.</param>
    /// <returns>The ids (none for an empty setting), or null when an item is not one.</returns>
    private static HashSet<int>? Ids(string? value)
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

        return ids;
    }
}
