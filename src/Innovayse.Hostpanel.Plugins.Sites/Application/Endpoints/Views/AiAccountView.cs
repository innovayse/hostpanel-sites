namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The client's AI account as the portal shows it. It never carries the key, only its first characters.</summary>
/// <param name="Connected">Whether a key is connected.</param>
/// <param name="StatusText">"Connected" or "Not connected", in the reader's language.</param>
/// <param name="Code">The connection code: the owner reference the client scopes its key to.</param>
/// <param name="KeyPrefix">The first characters of the connected key, or null.</param>
/// <param name="ConnectedAt">When the key was connected, or null.</param>
/// <param name="ApiKeysUrl">The AI account page that creates a key for this code, or null while the operator set no address.</param>
/// <param name="AccountUrl">The AI account, where credits are bought, or null while the operator set no address.</param>
/// <param name="AccountAddress">The account address as text, or a sentence saying to ask the provider.</param>
internal sealed record AiAccountView(
    bool Connected,
    string StatusText,
    string Code,
    string? KeyPrefix,
    DateTimeOffset? ConnectedAt,
    string? ApiKeysUrl,
    string? AccountUrl,
    string AccountAddress);
