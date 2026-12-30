using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// The plugin-wide records, in the store the host gives the plugin for every client alike: <c>panel-connection</c> the
/// owner's key (encrypted) with its prefix, <c>panel-pending</c> a connection being made, <c>panel-prefix</c> the prefix
/// of the last connection (kept on disconnect, because sites were made under it), <c>panel-departed</c> what was known of
/// the account last disconnected, <c>waiting-packs</c> the packs to put back on sale and <c>selling</c> the selling settings.
/// A record that does not read counts as missing, and is logged.
/// </summary>
internal sealed class PanelStore
{
    /// <summary>The key of the connection.</summary>
    public const string ConnectionKey = "panel-connection";

    /// <summary>The key of the connection being made.</summary>
    public const string PendingKey = "panel-pending";

    /// <summary>The key of the prefix.</summary>
    public const string PrefixKey = "panel-prefix";

    /// <summary>The key of the selling settings.</summary>
    public const string SellingKey = "selling";

    /// <summary>The key of what was known of the account last disconnected.</summary>
    public const string DepartedKey = "panel-departed";

    /// <summary>The key of the packs to put back on sale once connected.</summary>
    public const string WaitingPacksKey = "waiting-packs";

    /// <summary>JSON of the records.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The plugin-wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Encrypts and decrypts the secrets.</summary>
    private readonly IPanelSecretProtector _protector;

    /// <summary>The prefix of sites made before any connection.</summary>
    private readonly string _legacyPrefix;

    /// <summary>Logger; never handed a secret.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelStore"/> class.</summary>
    /// <param name="store">The plugin-wide store.</param>
    /// <param name="protector">Encrypts and decrypts the secrets.</param>
    /// <param name="legacyPrefix">The prefix of sites made before any connection.</param>
    /// <param name="logger">Logger; never handed a secret.</param>
    public PanelStore(IPluginStore store, IPanelSecretProtector protector, string legacyPrefix, ILogger logger)
    {
        _store = store;
        _protector = protector;
        _legacyPrefix = legacyPrefix;
        _logger = logger;
    }

    /// <summary>The owner's connection, or null when none is stored or its key does not decrypt.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection.</returns>
    public async Task<PanelConnection?> ConnectionAsync(CancellationToken ct)
    {
        if (await ReadAsync<ConnectionRecord>(ConnectionKey, ct) is not { } record)
        {
            return null;
        }

        if (_protector.Unprotect(record.KeyCipher) is { } value && AiApiKey.TryParse(value, out var key))
        {
            return new PanelConnection(key, record.Prefix, record.OrganizationName);
        }

        _logger.LogWarning("The stored panel key does not decrypt; the panel is treated as not connected.");
        return null;
    }

    /// <summary>Keeps a connection and remembers its prefix.</summary>
    /// <param name="keyCipher">The encrypted key.</param>
    /// <param name="prefix">The server's prefix.</param>
    /// <param name="organizationName">The organization.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task SaveConnectionAsync(string keyCipher, string prefix, string organizationName, CancellationToken ct)
    {
        await _store.SetAsync(PrefixKey, prefix, ct);
        await WriteAsync(ConnectionKey, new ConnectionRecord(keyCipher, prefix, organizationName), ct);
        await _store.RemoveAsync(DepartedKey, ct);
    }

    /// <summary>Forgets the connection and any connection being made; the prefix stays.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task DisconnectAsync(CancellationToken ct)
    {
        await _store.RemoveAsync(ConnectionKey, ct);
        await _store.RemoveAsync(PendingKey, ct);
    }

    /// <summary>The prefix of the last connection, or null when the panel was never connected.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The prefix.</returns>
    public Task<string?> ConnectedPrefixAsync(CancellationToken ct) => _store.GetAsync(PrefixKey, ct);

    /// <summary>The prefix of the clients' owner references: the last connection's, else the one sites were made under before.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The prefix.</returns>
    public async Task<string> OwnerPrefixAsync(CancellationToken ct) => await ConnectedPrefixAsync(ct) ?? _legacyPrefix;

    /// <summary>The connection being made, or null.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record.</returns>
    public Task<PendingConnection?> PendingAsync(CancellationToken ct) => ReadAsync<PendingConnection>(PendingKey, ct);

    /// <summary>Keeps the connection being made.</summary>
    /// <param name="pending">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SavePendingAsync(PendingConnection pending, CancellationToken ct) => WriteAsync(PendingKey, pending, ct);

    /// <summary>Forgets the connection being made.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ForgetPendingAsync(CancellationToken ct) => _store.RemoveAsync(PendingKey, ct);

    /// <summary>The selling settings.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The settings, <see cref="SellingSettings.None"/> before any was saved.</returns>
    public async Task<SellingSettings> SellingAsync(CancellationToken ct) =>
        await ReadAsync<SellingSettings>(SellingKey, ct) ?? SellingSettings.None;

    /// <summary>Saves the selling settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveSellingAsync(SellingSettings settings, CancellationToken ct) => WriteAsync(SellingKey, settings, ct);

    /// <summary>What was known of the account last disconnected, or null.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record.</returns>
    public Task<DepartedAccount?> DepartedAsync(CancellationToken ct) => ReadAsync<DepartedAccount>(DepartedKey, ct);

    /// <summary>Keeps what is known of the account being disconnected.</summary>
    /// <param name="departed">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveDepartedAsync(DepartedAccount departed, CancellationToken ct) => WriteAsync(DepartedKey, departed, ct);

    /// <summary>The keys of the packs to put back on sale once connected.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The keys.</returns>
    public async Task<IReadOnlyList<string>> WaitingPacksAsync(CancellationToken ct) =>
        await ReadAsync<string[]>(WaitingPacksKey, ct) ?? [];

    /// <summary>Keeps the keys of the packs to put back on sale.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveWaitingPacksAsync(IReadOnlyList<string> keys, CancellationToken ct) => WriteAsync(WaitingPacksKey, keys, ct);

    /// <summary>Reads a record; one that does not read is missing.</summary>
    /// <typeparam name="T">The record.</typeparam>
    /// <param name="key">The key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or null.</returns>
    private async Task<T?> ReadAsync<T>(string key, CancellationToken ct)
        where T : class
    {
        if (await _store.GetAsync(key, ct) is not { } value)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(value, Json);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Stored record {Key} does not read; it is treated as missing.", key);
            return null;
        }
    }

    /// <summary>Writes a record.</summary>
    /// <typeparam name="T">The record.</typeparam>
    /// <param name="key">The key.</param>
    /// <param name="value">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private Task WriteAsync<T>(string key, T value, CancellationToken ct) => _store.SetAsync(key, JsonSerializer.Serialize(value, Json), ct);

    /// <summary>The stored connection.</summary>
    /// <param name="KeyCipher">The encrypted key.</param>
    /// <param name="Prefix">The server's prefix.</param>
    /// <param name="OrganizationName">The organization.</param>
    private sealed record ConnectionRecord(string KeyCipher, string Prefix, string OrganizationName);
}
