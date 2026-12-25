using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// The https address of the AI account where a client creates keys and buys credits. It has a built-in default, which
/// the operator can override in the host's configuration.
/// </summary>
internal sealed class AiAccountAddress
{
    /// <summary>The path, under the account address, of the page that creates API keys.</summary>
    private const string ApiKeysPath = "api-keys";

    /// <summary>Initializes a new instance of the <see cref="AiAccountAddress"/> class.</summary>
    /// <param name="url">The checked address, without a trailing slash.</param>
    private AiAccountAddress(string url)
    {
        Url = url;
    }

    /// <summary>Gets the account address, without a trailing slash.</summary>
    public string Url { get; }

    /// <summary>Reads an address: absolute https, with no user information, query or fragment.</summary>
    /// <param name="value">The setting.</param>
    /// <param name="address">The address, when the value is one.</param>
    /// <returns>True for an acceptable address.</returns>
    public static bool TryParse(string? value, [NotNullWhen(true)] out AiAccountAddress? address)
    {
        address = Uri.TryCreate(value, UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps
            && url.UserInfo.Length == 0
            && url.Query.Length == 0
            && url.Fragment.Length == 0
                ? new AiAccountAddress(url.AbsoluteUri.TrimEnd('/'))
                : null;
        return address is not null;
    }

    /// <summary>The page that creates a key scoped to one owner.</summary>
    /// <param name="ownerRef">The owner the key is for.</param>
    /// <returns>The address, with the owner as the escaped <c>scope</c> parameter.</returns>
    public string ApiKeysUrl(string ownerRef) => $"{Url}/{ApiKeysPath}?scope={Uri.EscapeDataString(ownerRef)}";
}
