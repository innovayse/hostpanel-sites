using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// The owner a hostpanel client is in the site service and the AI service. The rule is theirs (<c>SiteOwnerRef</c>,
/// <c>SitesOwnerRef</c>): trimmed, ASCII lowercased, <c>[a-z0-9:_-]</c>, 1 to 64 characters. A client's owner is the
/// owner reference prefix and the first 40 hex digits of the SHA-256 of the plugin-scoped <c>ClientRef</c> the host hands the
/// endpoints and fulfilment: sites and AI credits are client-level and kept under this reference, so the prefix must
/// not change once sites were made. The reference is hashed because it is mixed-case base64url, which the shared rule
/// would lowercase into collisions, and so the host's value never leaves it.
/// </summary>
internal static class OwnerRef
{
    /// <summary>The longest owner reference.</summary>
    public const int MaxLength = 64;

    /// <summary>
    /// The longest prefix, the AI service's own limit for a panel key; with the separator and 40 hex digits the reference stays
    /// within 64.
    /// </summary>
    public const int MaxPrefixLength = 23;

    /// <summary>The hex digits of the hash kept.</summary>
    private const int HashLength = 40;

    /// <summary>Trims and lowercases ASCII letters only; null is empty.</summary>
    /// <param name="value">The reference as sent.</param>
    /// <returns>The canonical form.</returns>
    public static string Normalize(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return string.Create(trimmed.Length, trimmed, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                var c = source[i];
                span[i] = c is >= 'A' and <= 'Z' ? (char)(c + 32) : c;
            }
        });
    }

    /// <summary>Whether a reference is valid once normalised.</summary>
    /// <param name="value">The candidate.</param>
    /// <returns><see langword="true"/> for 1 to 64 characters of <c>[a-z0-9:_-]</c>.</returns>
    public static bool IsValid(string? value)
    {
        var normal = Normalize(value);
        return normal.Length is > 0 and <= MaxLength
            && normal.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or ':' or '_' or '-');
    }

    /// <summary>
    /// Whether a prefix, from the settings or from the connected account, is one the AI service gives a panel: 1 to 23 of
    /// <c>[a-z0-9_-]</c>, so never the separator.
    /// </summary>
    /// <param name="prefix">The candidate.</param>
    /// <returns><see langword="true"/> when usable.</returns>
    public static bool IsValidPrefix(string? prefix) =>
        prefix is { Length: > 0 and <= MaxPrefixLength } && prefix.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-');

    /// <summary>The part of an owner reference after its prefix: the client's hash, the same under every prefix.</summary>
    /// <param name="ownerRef">An owner reference of this plugin.</param>
    /// <returns>The hash.</returns>
    public static string Hash(string ownerRef) => ownerRef[(ownerRef.IndexOf(':') + 1)..];

    /// <summary>The owner of a hostpanel client.</summary>
    /// <param name="prefix">The owner prefix in use.</param>
    /// <param name="clientRef">The plugin-scoped client reference.</param>
    /// <returns><c>{prefix}:{40 lower-hex of SHA-256(clientRef)}</c>, already canonical.</returns>
    /// <exception cref="ArgumentException">The prefix is not one <see cref="IsValidPrefix"/> takes, or the reference is blank.</exception>
    public static string FromClientRef(string prefix, string clientRef)
    {
        if (!IsValidPrefix(prefix))
        {
            throw new ArgumentException("The owner prefix must be 1 to 23 lowercase letters, digits, underscores or dashes.", nameof(prefix));
        }

        if (string.IsNullOrWhiteSpace(clientRef))
        {
            throw new ArgumentException("The client reference must not be blank: every client would share one owner.", nameof(clientRef));
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(clientRef)));
        return $"{prefix}:{hash[..HashLength]}";
    }
}
