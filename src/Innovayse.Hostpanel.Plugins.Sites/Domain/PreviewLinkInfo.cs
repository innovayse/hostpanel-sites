using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A short-lived, single-use link the site service issued to open a site's private preview or the admin of its live site.</summary>
/// <param name="Url">The link: the address with a signed token in its query. A credential, never logged.</param>
/// <param name="ExpiresAt">When the link stops being accepted.</param>
internal sealed record PreviewLinkInfo(string Url, DateTimeOffset ExpiresAt)
{
    /// <summary>Describes the link without its address, so a log line or exception can never carry the token.</summary>
    /// <returns>The expiry only.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"site link (expires {ExpiresAt:O})");
}
