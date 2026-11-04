namespace Innovayse.Hostpanel.Plugins.Sites.Upstream;

/// <summary>Where an upstream service is, the key it is called with, and how long an ordinary call may take.</summary>
/// <param name="BaseUrl">The service's base address.</param>
/// <param name="Key">The key; never logged, echoed or stored by the plugin.</param>
/// <param name="Timeout">The limit of one call; the chat stream is not held to it.</param>
internal sealed record UpstreamEndpoint(Uri BaseUrl, string Key, TimeSpan Timeout)
{
    /// <summary>Describes the endpoint without its key.</summary>
    /// <returns>The address and timeout.</returns>
    public override string ToString() => $"{BaseUrl} ({Timeout.TotalSeconds:0}s)";

    /// <summary>An absolute address under the base, whatever slashes either side carries.</summary>
    /// <param name="relative">The path and query, without a leading slash.</param>
    /// <returns>The address.</returns>
    public Uri Resolve(string relative) => new($"{BaseUrl.ToString().TrimEnd('/')}/{relative.TrimStart('/')}");
}
