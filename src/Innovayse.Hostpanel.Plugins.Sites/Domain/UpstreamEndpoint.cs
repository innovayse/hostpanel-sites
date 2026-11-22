using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>Where an upstream service is, the key it is called with, and how long an ordinary call may take.</summary>
/// <param name="BaseUrl">The service's base address.</param>
/// <param name="Key">The key; never logged, echoed or stored by the plugin.</param>
/// <param name="Timeout">
/// The limit of one call, of the start of a chat turn and of each silence of its stream (never of the whole stream).
/// </param>
/// <param name="AiKey">
/// The AI key the operator pasted from the AI service (the AI service endpoint only): the chat and its conversations go
/// to the key routes with it, so the key organization's credits pay; null when
/// none is set and the service key flow is used as before. Never logged, echoed or stored by the plugin.
/// </param>
internal sealed record UpstreamEndpoint(Uri BaseUrl, string Key, TimeSpan Timeout, string? AiKey = null)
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
