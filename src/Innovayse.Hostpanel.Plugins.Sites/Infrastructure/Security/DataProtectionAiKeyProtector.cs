using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.AspNetCore.DataProtection;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;

/// <summary>
/// Encrypts AI keys with the host's ASP.NET Core Data Protection, whose key ring the host keeps. Each owner has its own
/// protector purpose, so a stored value copied to another client does not decrypt.
/// </summary>
internal sealed class DataProtectionAiKeyProtector : IAiKeyProtector
{
    /// <summary>The purpose every protector of this plugin's AI keys starts with; changing it makes stored keys unreadable.</summary>
    private const string Purpose = "innovayse-sites.ai-key.v1";

    /// <summary>The host's data protection.</summary>
    private readonly IDataProtectionProvider _provider;

    /// <summary>Initializes a new instance of the <see cref="DataProtectionAiKeyProtector"/> class.</summary>
    /// <param name="provider">The host's data protection.</param>
    public DataProtectionAiKeyProtector(IDataProtectionProvider provider)
    {
        _provider = provider;
    }

    /// <inheritdoc />
    public string Protect(AiApiKey key, string ownerRef) => For(ownerRef).Protect(key.Value);

    /// <inheritdoc />
    public AiApiKey? Unprotect(string cipher, string ownerRef)
    {
        try
        {
            return AiApiKey.TryParse(For(ownerRef).Unprotect(cipher), out var key) ? key : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>The protector of one owner.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <returns>The protector.</returns>
    private IDataProtector For(string ownerRef) => _provider.CreateProtector(Purpose, ownerRef);
}
