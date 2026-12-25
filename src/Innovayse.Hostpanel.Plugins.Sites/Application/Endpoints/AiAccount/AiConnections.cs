using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;

/// <summary>
/// The AI accounts clients connected, one record <c>ai-account</c> in each client's own store: the key encrypted for that
/// client's owner, and when it was connected. A record that does not read or decrypt counts as not connected, and is logged.
/// </summary>
internal sealed class AiConnections
{
    /// <summary>The store key of the record.</summary>
    public const string StoreKey = "ai-account";

    /// <summary>JSON of the record.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Encrypts and decrypts the key.</summary>
    private readonly IAiKeyProtector _protector;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Logger; never handed a key.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AiConnections"/> class.</summary>
    /// <param name="protector">Encrypts and decrypts the key.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">Logger; never handed a key.</param>
    public AiConnections(IAiKeyProtector protector, TimeProvider time, ILogger logger)
    {
        _protector = protector;
        _time = time;
        _logger = logger;
    }

    /// <summary>The connected account of a client.</summary>
    /// <param name="store">The client's store.</param>
    /// <param name="ownerRef">The client's owner reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection, or null when the client connected none.</returns>
    public async Task<AiConnection?> FindAsync(IPluginStore store, string ownerRef, CancellationToken ct)
    {
        if (await store.GetAsync(StoreKey, ct) is not { } value)
        {
            return null;
        }

        Record? record = null;
        try
        {
            record = JsonSerializer.Deserialize<Record>(value, Json);
        }
        catch (JsonException)
        {
            // Reported below with every other record that does not read.
        }

        if (record?.Cipher is { Length: > 0 } cipher && _protector.Unprotect(cipher, ownerRef) is { } key)
        {
            return new AiConnection(key, record.ConnectedAt);
        }

        _logger.LogWarning("A stored AI key does not read; the client is treated as not connected.");
        return null;
    }

    /// <summary>Stores a client's key, replacing any earlier one.</summary>
    /// <param name="store">The client's store.</param>
    /// <param name="ownerRef">The client's owner reference.</param>
    /// <param name="key">The key the AI service accepted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveAsync(IPluginStore store, string ownerRef, AiApiKey key, CancellationToken ct) =>
        store.SetAsync(StoreKey, JsonSerializer.Serialize(new Record(_protector.Protect(key, ownerRef), _time.GetUtcNow()), Json), ct);

    /// <summary>Forgets a client's key.</summary>
    /// <param name="store">The client's store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task RemoveAsync(IPluginStore store, CancellationToken ct) => store.RemoveAsync(StoreKey, ct);

    /// <summary>The stored record.</summary>
    /// <param name="Cipher">The encrypted key.</param>
    /// <param name="ConnectedAt">When it was connected.</param>
    private sealed record Record(string Cipher, DateTimeOffset ConnectedAt);
}
