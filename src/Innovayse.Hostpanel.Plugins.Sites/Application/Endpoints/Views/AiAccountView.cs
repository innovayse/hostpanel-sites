namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The client's AI account as the portal shows it. It never carries the key, only its first characters.</summary>
/// <param name="HasKey">Whether a key is stored, taken or refused, so it can be replaced or disconnected.</param>
/// <param name="Connected">Whether a key is stored and the AI service does not refuse it.</param>
/// <param name="KeyRefused">Whether a key is stored that the AI service no longer takes, so the client must connect a new one.</param>
/// <param name="StatusText">"Connected", "Not connected" or "Needs a new key", in the reader's language.</param>
/// <param name="Code">The connection code: the owner reference the client scopes its key to.</param>
/// <param name="KeyPrefix">The first characters of the connected key, or null.</param>
/// <param name="ConnectedAt">When the key was connected, or null.</param>
/// <param name="ApiKeysUrl">The AI account page that creates a key for this code.</param>
/// <param name="AccountUrl">The AI account, where credits are bought.</param>
/// <param name="AccountAddress">The account address as text.</param>
internal sealed record AiAccountView(
    bool HasKey,
    bool Connected,
    bool KeyRefused,
    string StatusText,
    string Code,
    string? KeyPrefix,
    DateTimeOffset? ConnectedAt,
    string ApiKeysUrl,
    string AccountUrl,
    string AccountAddress);
