namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>Encrypts the panel's secrets (its key and a device code) for the store and reads them back.</summary>
internal interface IPanelSecretProtector
{
    /// <summary>Encrypts a secret.</summary>
    /// <param name="secret">The secret.</param>
    /// <returns>The cipher text.</returns>
    public string Protect(string secret);

    /// <summary>Decrypts a stored secret.</summary>
    /// <param name="cipher">The cipher text.</param>
    /// <returns>The secret, or null when the text does not decrypt.</returns>
    public string? Unprotect(string cipher);
}
