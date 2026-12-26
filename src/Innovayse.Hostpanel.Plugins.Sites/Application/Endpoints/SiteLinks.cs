using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The plugin's records in the host's store, which keys them by plugin and client, so another client never reads them:
/// <c>site:{serviceId}</c> the site of a live service, <c>conv:{serviceId}</c> the conversation, <c>chat:{serviceId}</c> the last 40 messages,
/// <c>turn:{serviceId}</c> the turn whose answer the history does not hold yet, <c>launch:{serviceId}</c> when the site service last
/// refused to create the site because the owner is not on its launch allow-list.
/// Each record is stored as JSON text, written and read only by <c>WriteAsync</c> and <c>ReadAsync</c>; a record that
/// does not read is treated as missing, and logged.
/// </summary>
internal sealed class SiteLinks
{
    /// <summary>The most messages kept.</summary>
    public const int MaxChatMessages = 40;

    /// <summary>The longest message kept.</summary>
    public const int MaxChatText = 4000;

    /// <summary>JSON of the records.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new SiteStateJsonConverter() },
    };

    /// <summary>The store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SiteLinks"/> class.</summary>
    /// <param name="store">The client's store.</param>
    /// <param name="logger">Logger.</param>
    public SiteLinks(IPluginStore store, ILogger logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>The site of a live service, or null.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or null.</returns>
    public Task<SiteRecord?> SiteAsync(int serviceId, CancellationToken ct) => ReadAsync<SiteRecord>(Key("site", serviceId), ct);

    /// <summary>Saves the site of a live service.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveSiteAsync(int serviceId, SiteRecord record, CancellationToken ct) => WriteAsync(Key("site", serviceId), record, ct);

    /// <summary>The conversation of a live service, or null.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The conversation id, or null.</returns>
    public async Task<Guid?> ConversationAsync(int serviceId, CancellationToken ct) =>
        (await ReadAsync<ConversationRecord>(Key("conv", serviceId), ct))?.ConversationId;

    /// <summary>Keeps the conversation of a live service.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveConversationAsync(int serviceId, Guid conversationId, CancellationToken ct) =>
        WriteAsync(Key("conv", serviceId), new ConversationRecord(conversationId), ct);

    /// <summary>Forgets the conversation of a live service; the next message starts a new one.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ForgetConversationAsync(int serviceId, CancellationToken ct) => _store.RemoveAsync(Key("conv", serviceId), ct);

    /// <summary>The turn whose answer the history does not hold yet, or null.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or null.</returns>
    public Task<PendingTurn?> PendingTurnAsync(int serviceId, CancellationToken ct) => ReadAsync<PendingTurn>(Key("turn", serviceId), ct);

    /// <summary>Remembers that a turn runs whose answer the history does not hold yet.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="turn">The turn.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SavePendingTurnAsync(int serviceId, PendingTurn turn, CancellationToken ct) => WriteAsync(Key("turn", serviceId), turn, ct);

    /// <summary>Forgets the pending turn: its answer is in the history, or there is none to wait for.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ForgetPendingTurnAsync(int serviceId, CancellationToken ct) => _store.RemoveAsync(Key("turn", serviceId), ct);

    /// <summary>When the site service last refused to create the site because the owner is not on its launch allow-list, or null.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The time of the refusal, or null.</returns>
    public async Task<DateTimeOffset?> LaunchRefusedAsync(int serviceId, CancellationToken ct) =>
        (await ReadAsync<LaunchRefusal>(Key("launch", serviceId), ct))?.At;

    /// <summary>Remembers that the site service refused to create the site because the owner is not admitted yet.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="at">When.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SaveLaunchRefusedAsync(int serviceId, DateTimeOffset at, CancellationToken ct) =>
        WriteAsync(Key("launch", serviceId), new LaunchRefusal(at), ct);

    /// <summary>Forgets a launch refusal: the owner was admitted and the site got further.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ForgetLaunchRefusedAsync(int serviceId, CancellationToken ct) => _store.RemoveAsync(Key("launch", serviceId), ct);

    /// <summary>
    /// The kept chat messages, oldest first. A message the client sent again after its turn failed (the host gives a
    /// failed message back to the field) is one message: a run of the same user message is kept once.
    /// </summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The messages.</returns>
    public async Task<IReadOnlyList<ChatEntry>> ChatAsync(int serviceId, CancellationToken ct)
    {
        var kept = await ReadAsync<List<ChatEntry>>(Key("chat", serviceId), ct) ?? [];
        var chat = new List<ChatEntry>(kept.Count);
        foreach (var entry in kept)
        {
            if (!IsRetry(chat, entry))
            {
                chat.Add(entry);
            }
        }

        return chat;
    }

    /// <summary>Adds a message to the kept chat, cut to 4000 characters, keeping the last 40; a repeated user message is not added again.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="role"><c>user</c> or <c>assistant</c>.</param>
    /// <param name="text">The text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task AppendChatAsync(int serviceId, string role, string text, CancellationToken ct)
    {
        var chat = (await ChatAsync(serviceId, ct)).ToList();
        var entry = new ChatEntry(role, text.Length > MaxChatText ? text[..MaxChatText] : text);
        if (IsRetry(chat, entry))
        {
            return;
        }

        chat.Add(entry);
        await WriteAsync(Key("chat", serviceId), chat.TakeLast(MaxChatMessages).ToList(), ct);
    }

    /// <summary>
    /// Adds the answer of the turn the kept chat ends with: only when it ends with the user's message, so the stream and the
    /// history, which both close a turn, keep its answer once.
    /// </summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="text">The answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True when it was added.</returns>
    public async Task<bool> AppendAnswerAsync(int serviceId, string text, CancellationToken ct)
    {
        var chat = await ChatAsync(serviceId, ct);
        if (chat.Count == 0 || chat[^1].Role != ChatRoles.User)
        {
            return false;
        }

        await AppendChatAsync(serviceId, ChatRoles.Assistant, text, ct);
        return true;
    }

    /// <summary>Whether a message repeats the user message the chat ends with: the same message sent again.</summary>
    /// <param name="chat">The chat so far.</param>
    /// <param name="entry">The message.</param>
    /// <returns>True for a repeat.</returns>
    private static bool IsRetry(List<ChatEntry> chat, ChatEntry entry) =>
        entry.Role == ChatRoles.User && chat.Count > 0 && chat[^1] == entry;

    /// <summary>Forgets the conversation, the kept chat and the pending turn.</summary>
    /// <param name="serviceId">The live service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task ResetChatAsync(int serviceId, CancellationToken ct)
    {
        await _store.RemoveAsync(Key("conv", serviceId), ct);
        await _store.RemoveAsync(Key("chat", serviceId), ct);
        await _store.RemoveAsync(Key("turn", serviceId), ct);
    }

    /// <summary>A record key.</summary>
    /// <param name="kind">The record kind.</param>
    /// <param name="id">The service id.</param>
    /// <returns>The key.</returns>
    private static string Key(string kind, int id) => string.Create(CultureInfo.InvariantCulture, $"{kind}:{id}");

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
    /// <param name="key">The key.</param>
    /// <param name="value">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private Task WriteAsync(string key, object value, CancellationToken ct) =>
        _store.SetAsync(key, JsonSerializer.Serialize(value, value.GetType(), Json), ct);

    /// <summary>The conversation of a live service.</summary>
    /// <param name="ConversationId">The conversation.</param>
    private sealed record ConversationRecord(Guid ConversationId);

    /// <summary>A launch refusal of the site service.</summary>
    /// <param name="At">When it was answered.</param>
    private sealed record LaunchRefusal(DateTimeOffset At);
}
