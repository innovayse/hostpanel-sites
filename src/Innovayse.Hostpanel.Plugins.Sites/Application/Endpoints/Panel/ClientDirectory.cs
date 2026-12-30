using System.Text.Encodings.Web;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// What the owner can call a client by, for the balances table: the client's display name (the company, else the person),
/// learnt when the client uses the builder, and the client number, learnt when a pack is delivered. Nothing else about a
/// client is kept. The plugin-wide store holds at most <see cref="PluginStoreLimits.MaxKeys"/> keys, too few for a record
/// per client, so the records share <c>client-names-0</c> to <c>client-names-f</c> by the first digit of the owner hash. A
/// full record takes no further client, who is then shown by number or short reference. Two writes at once may lose one
/// name; the client's next visit writes it again.
/// </summary>
internal sealed class ClientDirectory
{
    /// <summary>The start of the records' keys.</summary>
    public const string KeyStart = "client-names-";

    /// <summary>The longest record, in characters: the host's cap on a stored value.</summary>
    private const int MaxRecordLength = 65536;

    /// <summary>The longest name kept, in characters.</summary>
    private const int MaxNameLength = 64;

    /// <summary>JSON of the records; letters of any script stay one character each, the values are never put in a page.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The plugin-wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Logger; never handed a name.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ClientDirectory"/> class.</summary>
    /// <param name="store">The plugin-wide store.</param>
    /// <param name="logger">Logger; never handed a name.</param>
    public ClientDirectory(IPluginStore store, ILogger logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>Keeps the name the host has for the client of a call, when it changed; a host that gives none changes nothing.</summary>
    /// <param name="host">The host API of a client area call.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task RememberNameAsync(IPluginHostApi host, string ownerRef, CancellationToken ct)
    {
        PluginClientProfile? profile;
        try
        {
            profile = await host.GetProfileAsync(ct);
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("A client's name could not be read: {Failure}", ex.Failure);
            return;
        }

        if (CleanName(profile?.Name) is { } name)
        {
            await UpdateAsync(ownerRef, entry => entry with { Name = name }, ct);
        }
    }

    /// <summary>Keeps the client number of a delivery.</summary>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="clientId">The host's client number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task RememberNumberAsync(string ownerRef, int clientId, CancellationToken ct) =>
        UpdateAsync(ownerRef, entry => entry with { Number = clientId }, ct);

    /// <summary>What is known of each of some clients.</summary>
    /// <param name="ownerRefs">The clients' owners.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The entries by owner reference; a client nothing is known of has none.</returns>
    public async Task<IReadOnlyDictionary<string, ClientEntry>> FindAsync(IReadOnlyCollection<string> ownerRefs, CancellationToken ct)
    {
        var found = new Dictionary<string, ClientEntry>(StringComparer.Ordinal);
        foreach (var group in ownerRefs.Where(ownerRef => OwnerRef.Hash(ownerRef).Length > 0).GroupBy(KeyOf))
        {
            var record = await ReadAsync(group.Key, ct);
            foreach (var ownerRef in group)
            {
                if (record.TryGetValue(OwnerRef.Hash(ownerRef), out var entry))
                {
                    found[ownerRef] = entry;
                }
            }
        }

        return found;
    }

    /// <summary>The key of the record a client is in.</summary>
    /// <param name="ownerRef">The client's owner.</param>
    /// <returns>The key; a character the store would refuse goes to the first record.</returns>
    private static string KeyOf(string ownerRef)
    {
        var first = OwnerRef.Hash(ownerRef)[0];
        return KeyStart + (char.IsAsciiHexDigitLower(first) ? first : '0');
    }

    /// <summary>A display name fit to keep: trimmed, without control characters, cut to the longest kept.</summary>
    /// <param name="name">The name as the host has it.</param>
    /// <returns>The name, or null when there is none or it is an email address, which is not kept.</returns>
    private static string? CleanName(string? name)
    {
        var clean = new string((name ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > MaxNameLength)
        {
            clean = clean[..(char.IsHighSurrogate(clean[MaxNameLength - 1]) ? MaxNameLength - 1 : MaxNameLength)];
        }

        return clean.Length == 0 || clean.Contains('@', StringComparison.Ordinal) ? null : clean;
    }

    /// <summary>Changes a client's entry and saves the record when that changed it.</summary>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="change">The change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task UpdateAsync(string ownerRef, Func<ClientEntry, ClientEntry> change, CancellationToken ct)
    {
        var key = KeyOf(ownerRef);
        var record = await ReadAsync(key, ct);
        var hash = OwnerRef.Hash(ownerRef);
        var current = record.GetValueOrDefault(hash);
        var changed = change(current ?? new ClientEntry(null, null));
        if (changed == current)
        {
            return;
        }

        record[hash] = changed;
        var value = JsonSerializer.Serialize(record, Json);
        if (value.Length > MaxRecordLength)
        {
            _logger.LogInformation("The record {Key} of client names is full.", key);
            return;
        }

        try
        {
            await _store.SetAsync(key, value, ct);
        }
        catch (PluginStoreQuotaException)
        {
            _logger.LogWarning("The plugin store is full; a client name was not kept.");
        }
    }

    /// <summary>One record; one that does not read is empty.</summary>
    /// <param name="key">The key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The entries by owner hash.</returns>
    private async Task<Dictionary<string, ClientEntry>> ReadAsync(string key, CancellationToken ct)
    {
        if (await _store.GetAsync(key, ct) is { } value)
        {
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, ClientEntry>>(value, Json) ?? [];
            }
            catch (JsonException)
            {
                _logger.LogWarning("Stored record {Key} does not read; it is treated as missing.", key);
            }
        }

        return [];
    }
}
