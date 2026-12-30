using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>Where an upstream service is, the plugin's key of it if it has one, and how long an ordinary call may take.</summary>
/// <param name="BaseUrl">The service's base address.</param>
/// <param name="Key">
/// The key of the service from the settings, never logged, echoed or stored by the plugin; null for the AI service, which is
/// called with the owner's panel key, given with each call.
/// </param>
/// <param name="Timeout">
/// The limit of one call, of the start of a chat turn and of each silence of its stream (never of the whole stream).
/// </param>
internal sealed record UpstreamEndpoint(Uri BaseUrl, string? Key, TimeSpan Timeout)
{
    /// <summary>Describes the endpoint without its key.</summary>
    /// <returns>The address and timeout.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{BaseUrl} ({Timeout.TotalSeconds:0}s)");

    /// <summary>An absolute address under the base, whatever slashes either side carries.</summary>
    /// <param name="relative">The path and query, without a leading slash.</param>
    /// <returns>The address.</returns>
    public Uri Resolve(string relative) =>
        new(string.Create(
            CultureInfo.InvariantCulture, $"{BaseUrl.ToString().TrimEnd('/')}/{relative.TrimStart('/')}"));
}
