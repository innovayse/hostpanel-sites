using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;

/// <summary>Encrypts the panel's secrets with the host's ASP.NET Core Data Protection, whose key ring the host keeps.</summary>
internal sealed class DataProtectionPanelSecretProtector : IPanelSecretProtector
{
    /// <summary>The purpose of this plugin's panel secrets; changing it makes stored ones unreadable.</summary>
    private const string Purpose = "innovayse-sites.panel-secret.v1";

    /// <summary>The protector.</summary>
    private readonly IDataProtector _protector;

    /// <summary>Initializes a new instance of the <see cref="DataProtectionPanelSecretProtector"/> class.</summary>
    /// <param name="provider">The host's data protection.</param>
    public DataProtectionPanelSecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector(Purpose);
    }

    /// <inheritdoc />
    public string Protect(string secret) => _protector.Protect(secret);

    /// <inheritdoc />
    public string? Unprotect(string cipher)
    {
        try
        {
            return _protector.Unprotect(cipher);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
