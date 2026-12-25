using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>Encrypts a client's AI key for the store, bound to the owner it belongs to, and reads it back.</summary>
internal interface IAiKeyProtector
{
    /// <summary>Encrypts a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="ownerRef">The owner of the key; only the same owner can read it back.</param>
    /// <returns>The cipher text.</returns>
    public string Protect(AiApiKey key, string ownerRef);

    /// <summary>Decrypts a stored key.</summary>
    /// <param name="cipher">The cipher text.</param>
    /// <param name="ownerRef">The owner it was encrypted for.</param>
    /// <returns>The key, or null when the text does not decrypt for this owner.</returns>
    public AiApiKey? Unprotect(string cipher, string ownerRef);
}
