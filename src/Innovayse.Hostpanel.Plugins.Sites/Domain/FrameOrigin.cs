using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// The one origin the site service lets frame a site's private preview (its CSP <c>frame-ancestors</c>): the client portal's
/// address reduced to <c>https://host[:port]</c>, lowercase, with no path, query, fragment or user info and no default port.
/// </summary>
internal static class FrameOrigin
{
    /// <summary>The origin of an address, or null when the address cannot name one the site service accepts.</summary>
    /// <param name="address">The client portal's address, or null when none is configured.</param>
    /// <returns>The origin, or null for no address, a scheme other than https, user info, or a host that is not a name or an IPv4 address.</returns>
    public static string? Of(Uri? address)
    {
        if (address is null
            || !address.IsAbsoluteUri
            || address.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(address.UserInfo)
            || address.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4)
            || address.IdnHost.Contains('*', StringComparison.Ordinal))
        {
            return null;
        }

        var host = address.IdnHost.ToLowerInvariant();
        return address.IsDefaultPort
            ? $"https://{host}"
            : string.Create(CultureInfo.InvariantCulture, $"https://{host}:{address.Port}");
    }
}
