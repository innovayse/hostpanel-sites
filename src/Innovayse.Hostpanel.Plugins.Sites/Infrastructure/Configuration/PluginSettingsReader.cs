using System.Globalization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;

/// <summary>
/// Reads the plugin's settings from the configuration the host builds for it (keys
/// <c>integration:innovayse-sites:{field}</c>). A missing or blank service address, owner prefix or AI account address
/// takes its built-in default. A value is checked here, once, and a bad one is reported by its field name only, so no
/// key ever reaches a status line, a reply or a log.
/// </summary>
internal static class PluginSettingsReader
{
    /// <summary>Reads and checks the settings.</summary>
    /// <param name="configuration">The configuration the host built for the plugin.</param>
    /// <returns>The settings, or the first field at fault.</returns>
    public static SettingsRead Read(IConfiguration configuration)
    {
        string? Value(string field) => configuration[$"integration:{PluginSettings.PluginId}:{field}"]?.Trim();
        string ValueOr(string field, string fallback) => Value(field) is { Length: > 0 } value ? value : fallback;
        SettingsRead Invalid(string field) => new(null, field);

        if (ServiceUrl(ValueOr("sitesApiBaseUrl", PluginSettings.DefaultSitesApiBaseUrl)) is not { } sitesUrl)
        {
            return Invalid("sitesApiBaseUrl");
        }

        if (Value("sitesApiKey") is not { Length: > 0 } sitesKey)
        {
            return Invalid("sitesApiKey");
        }

        if (ServiceUrl(ValueOr("aiApiBaseUrl", PluginSettings.DefaultAiApiBaseUrl)) is not { } aiUrl)
        {
            return Invalid("aiApiBaseUrl");
        }

        var prefix = ValueOr("ownerPrefix", PluginSettings.DefaultOwnerPrefix);
        if (!OwnerRef.IsValidPrefix(prefix))
        {
            return Invalid("ownerPrefix");
        }

        if (!AiAccountAddress.TryParse(ValueOr("aiAccountUrl", PluginSettings.DefaultAiAccountUrl), out var accountUrl))
        {
            return Invalid("aiAccountUrl");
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

        return new SettingsRead(
            new PluginSettings(
                new UpstreamEndpoint(sitesUrl, sitesKey, limit),
                new UpstreamEndpoint(aiUrl, null, limit),
                prefix,
                accountUrl,
                nameservers,
                previewPort,
                clientPortalUrl),
            null);
    }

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
}
