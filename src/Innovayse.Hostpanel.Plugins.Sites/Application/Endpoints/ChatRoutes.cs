using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Ui;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The chat of a site: a message goes to innovayse-ai as the client's owner and the answer streams back event by event
/// (nothing is buffered; the caller's disconnect, which the host signals on the stream's enumerator, ends the stream, while
/// innovayse-ai runs the turn to its end and the history reads its answer from there); the history, its status and a new conversation.
/// </summary>
internal sealed class ChatRoutes
{
    /// <summary>The member of the send body that carries the message.</summary>
    private const string MessageProperty = "message";

    /// <summary>
    /// What a refused start of a turn carries instead of the exception's own text, which may hold upstream detail;
    /// <c>{0}</c> is the upstream error code.
    /// </summary>
    private const string StartRefusedFormat = "innovayse-ai refused the turn: {0}.";

    /// <summary>What separates the parts of an answer as the history keeps it.</summary>
    private const string PartSeparator = "\n\n";

    /// <summary>How long a turn stays silent before it says it is still there; well under the host's limit on a silent stream.</summary>
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(10);

    /// <summary>The longest message.</summary>
    public const int MaxMessageLength = 8000;

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-ai.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>innovayse-sites, for the confinement of a scoped turn.</summary>
    private readonly ISitesApi _sitesApi;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _sites;

    /// <summary>Looks a selection up in the plugin's own copy of the version.</summary>
    private readonly SelectionRoutes _selection;

    /// <summary>Writes the card closing a turn from the version's real state.</summary>
    private readonly TurnResults _results;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ChatRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="sitesApi">innovayse-sites, for the confinement of a scoped turn.</param>
    /// <param name="sites">Reads the site behind the service.</param>
    /// <param name="selection">Looks a selection up in the plugin's own copy of the version.</param>
    /// <param name="results">Writes the card closing a turn.</param>
    /// <param name="logger">Logger.</param>
    public ChatRoutes(PluginSettings settings, IAiSitesApi ai, ISitesApi sitesApi, SiteRoutes sites, SelectionRoutes selection, TurnResults results, ILogger logger)
    {
        _settings = settings;
        _ai = ai;
        _sitesApi = sitesApi;
        _sites = sites;
        _selection = selection;
        _results = results;
        _logger = logger;
    }

    /// <summary>
    /// Sends a message. A refusal before the turn (no site, no credits, suspended hosting) is a one-event stream the chat
    /// block shows. The turn itself, from keeping the message to the last event, runs only while the host reads the stream.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">The request's cancellation token, for the checks before the stream; the host ends the stream itself.</param>
    /// <returns>The stream, or 400 for a missing or too long message.</returns>
    public async Task<PluginReply> SendAsync(RouteContext route, CancellationToken ct)
    {
        var body = route.Body();
        var message = body is { } json && json.TryGetProperty(MessageProperty, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : string.Empty;
        if (message.Length is 0 or > MaxMessageLength)
        {
            return route.Problem(HttpStatusCode.BadRequest, TextKeys.ChatBadMessage, MaxMessageLength);
        }

        if (!route.Services.ProdIsActive)
        {
            return One(Texts.Get(TextKeys.SiteSuspended, route.Language));
        }

        var (site, problem) = await _sites.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? One(Texts.Get(TextKeys.ChatNoSite, route.Language));
        }

        if (!route.Services.HasActiveCredits)
        {
            return One(Texts.Get(TextKeys.ChatOrderCredits, route.Language, _settings.OrderUrl?.ToString() ?? string.Empty));
        }

        if (body is { } sent && sent.TryGetProperty(SelectionRoutes.SelectionMember, out var claimed))
        {
            return await ScopedAsync(route, site, message, claimed, ct);
        }

        // No selection: whatever a turn cut off earlier left behind should not confine this one. A failed clear is logged and
        // does not stop the message: plain chat must survive an outage or an older sites service, and a scope left behind can
        // only narrow what this turn may change, never widen it.
        await EndScopeAsync(site.Id);
        return PluginReply.Stream(TurnAsync(route, site, message, message, CancellationToken.None));
    }

    /// <summary>
    /// Sends a message with a selection. The claim is checked here against the version on the preview, the scope is set before
    /// the AI hears of the turn, and what the AI is told comes from the plugin's lookup alone.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="site">The site.</param>
    /// <param name="message">The customer's message.</param>
    /// <param name="claimed">The selection the browser claims.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The stream, or a problem the composer shows: the selection stays the customer's to make again.</returns>
    private async Task<PluginReply> ScopedAsync(RouteContext route, SiteInfo site, string message, JsonElement claimed, CancellationToken ct)
    {
        if (PreviewSelection.Parse(claimed) is not { } selection)
        {
            return route.Problem(HttpStatusCode.BadRequest, TextKeys.SelectionInvalid);
        }

        var (version, elements) = await _selection.ElementsOnPreviewAsync(site, selection.ReleaseId, ct);
        if (version is not { } number)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SelectionStale);
        }

        var byId = elements.ToDictionary(element => element.Id, StringComparer.Ordinal);
        if (!selection.Ids.All(byId.ContainsKey))
        {
            return route.Problem(HttpStatusCode.UnprocessableEntity, TextKeys.SelectionInvalid);
        }

        try
        {
            await _sitesApi.SetEditScopeAsync(site.Id, number, selection.Ids, ct);
        }
        catch (UpstreamException ex) when (ex.Code is UpstreamCodes.EditScopeBaseMoved or UpstreamCodes.EditScopeInvalid)
        {
            return ex.Code == UpstreamCodes.EditScopeBaseMoved
                ? route.Problem(HttpStatusCode.Conflict, TextKeys.SelectionBaseMoved)
                : route.Problem(HttpStatusCode.UnprocessableEntity, TextKeys.SelectionInvalid);
        }

        var prompt = SelectionPrompt.Compose(message, number, selection.Ids.Select(id => byId[id]).ToList());
        return PluginReply.Stream(ConfinedTurnAsync(route, site, message, prompt));
    }

    /// <summary>
    /// A turn under a scope, whose confinement ends with it however it ends. A version already committed stays confined, so a
    /// stream cut off here can free nothing; a clear that fails leaves the scope for the next message to replace.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="site">The site.</param>
    /// <param name="message">The customer's message, which the history keeps.</param>
    /// <param name="prompt">What the AI receives.</param>
    /// <returns>The chat block's events.</returns>
    private async IAsyncEnumerable<PluginEvent> ConfinedTurnAsync(RouteContext route, SiteInfo site, string message, string prompt)
    {
        try
        {
            await foreach (var shown in TurnAsync(route, site, message, prompt, CancellationToken.None))
            {
                yield return shown;
            }
        }
        finally
        {
            await EndScopeAsync(site.Id);
        }
    }

    /// <summary>Ends a turn's confinement.</summary>
    /// <param name="siteId">The site.</param>
    /// <returns>A task; a failure is logged, never thrown over the turn's own outcome.</returns>
    private async Task EndScopeAsync(Guid siteId)
    {
        try
        {
            await _sitesApi.ClearEditScopeAsync(siteId, CancellationToken.None);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The edit scope of site {SiteId} could not be cleared: {Code} {Status}", siteId, ex.Code, ex.Status);
        }
    }

    /// <summary>
    /// The kept chat history. While innovayse-ai still runs a turn whose stream was cut off, it ends with a sentence saying
    /// so, which is not kept; once that turn has ended, its answer is added to the history first (see <see cref="SettleAsync"/>).
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The messages, oldest first.</returns>
    public async Task<PluginReply> HistoryAsync(RouteContext route, CancellationToken ct)
    {
        var (chat, running) = await SettleAsync(route, ct);
        return RouteContext.Ok(running
            ? [.. chat, new ChatEntry(ChatRoles.Assistant, Texts.Get(TextKeys.ChatStillWorking, route.Language))]
            : chat);
    }

    /// <summary>Whether innovayse-ai still runs the chat's last turn; a turn that has ended is settled into the history first.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ running }</c>.</returns>
    public async Task<PluginReply> StatusAsync(RouteContext route, CancellationToken ct)
    {
        var (_, running) = await SettleAsync(route, ct);
        return RouteContext.Ok(new ChatStatusView(running));
    }

    /// <summary>
    /// Settles a turn whose stream may have been cut off. Without a pending turn the kept chat is the answer and innovayse-ai
    /// is not asked. With one, the conversation is read: while a turn runs nothing changes; once it has ended, its last
    /// answer (with the failure sentence when it was cut short, and the result card) is added when the kept chat still ends
    /// with the user's message, and the pending turn is forgotten. An innovayse-ai that does not know the route or the
    /// conversation (404, 405) leaves the history as it is, as before the route existed; one that fails keeps the pending
    /// turn for the next read.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The kept chat and whether a turn still runs.</returns>
    private async Task<(IReadOnlyList<ChatEntry> Chat, bool Running)> SettleAsync(RouteContext route, CancellationToken ct)
    {
        var chat = await route.Links.ChatAsync(route.ServiceId, ct);
        if (await route.Links.PendingTurnAsync(route.ServiceId, ct) is not { } pending
            || await route.Links.ConversationAsync(route.ServiceId, ct) is not { } conversationId)
        {
            return (chat, false);
        }

        var (site, _) = await _sites.SiteAsync(route, ct);
        if (site is null)
        {
            return (chat, false);
        }

        ConversationInfo? conversation;
        try
        {
            conversation = await _ai.GetConversationAsync(route.Owner, site.Id, conversationId, ct);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The conversation of service {ServiceId} could not be read: {Code} {Status}", route.ServiceId, ex.Code, ex.Status);
            return (chat, false);
        }

        if (conversation is { Running: true })
        {
            return (chat, true);
        }

        if (conversation?.Messages.LastOrDefault() is { Role: ChatRoles.Assistant } last && chat.Count > 0 && chat[^1].Role == ChatRoles.User)
        {
            var answer = await AnswerAsync(route, site with { LastVersionNumber = pending.LastVersionNumber }, last, ct);
            if (answer.Length > 0 && await route.Links.AppendAnswerAsync(route.ServiceId, answer, ct))
            {
                chat = await route.Links.ChatAsync(route.ServiceId, ct);
            }
        }

        await route.Links.ForgetPendingTurnAsync(route.ServiceId, ct);
        return (chat, false);
    }

    /// <summary>The answer of a turn read back from innovayse-ai, as the stream would have kept it.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="before">The site as it was when the turn started.</param>
    /// <param name="message">The AI's last answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The text to keep; empty when there is nothing.</returns>
    private async Task<string> AnswerAsync(RouteContext route, SiteInfo before, ConversationMessageInfo message, CancellationToken ct)
    {
        var answer = new StringBuilder(message.Content?.Trim() ?? string.Empty);
        if (message.Partial)
        {
            var sentence = Texts.Get(TextKeys.ChatFailed, route.Language);
            answer.Append(answer.Length == 0 ? sentence : PartSeparator + sentence);
        }

        if ((await _results.ReadAsync(before, route.Language, null, ct)).Card is { } card)
        {
            answer.Append(answer.Length == 0 ? string.Empty : PartSeparator).Append(card.Title).Append(PartSeparator).Append(card.Text);
        }

        return answer.ToString();
    }

    /// <summary>Starts a new conversation: the AI forgets this one and the history is cleared.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence.</returns>
    public async Task<PluginReply> ResetAsync(RouteContext route, CancellationToken ct)
    {
        await route.Links.ResetChatAsync(route.ServiceId, ct);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.ChatReset, route.Language)));
    }

    /// <summary>Starts a turn; innovayse-ai out of reach is a refusal like any other, shown in the stream.</summary>
    /// <param name="request">The turn.</param>
    /// <param name="ct">The stream's cancellation token.</param>
    /// <returns>The turn.</returns>
    private async Task<ChatTurn> StartAsync(ChatInstruction request, CancellationToken ct)
    {
        try
        {
            return await _ai.StartChatAsync(request, ct);
        }
        catch (UpstreamException ex)
        {
            return new ChatTurn(null, new ChatFailure(ex.Code, ex.Status, string.Format(CultureInfo.InvariantCulture, StartRefusedFormat, ex.Code)));
        }
    }

    /// <summary>The sentence for a turn the AI refused, logged by whose side the problem is on.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="failure">The refusal.</param>
    /// <returns>The sentence.</returns>
    private string RefusalText(RouteContext route, ChatFailure failure)
    {
        if (ChatEventMapper.IsAdminSide(failure.Code))
        {
            _logger.LogError("The AI refused a turn of service {ServiceId} because of a configuration problem: {Code}", route.ServiceId, failure.Code);
        }
        else
        {
            _logger.LogInformation("The AI refused a turn of service {ServiceId}: {Code}", route.ServiceId, failure.Code);
        }

        var text = ChatEventMapper.ErrorText(failure.Code, route.Language);
        return failure.Code == UpstreamCodes.BudgetExceeded && _settings.OrderUrl is { } order ? $"{text} {order}" : text;
    }

    /// <summary>A stream of one refusal sentence, which the chat block shows as the reply.</summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The reply.</returns>
    private static PluginReply One(string text) => PluginReply.Stream(OneAsync(text));

    /// <summary>
    /// Yields one refusal sentence as a <c>message</c>: the chat block's <c>error</c> is a name the host keeps for itself
    /// (<see cref="HostStreamEventNames"/>), and the stream ending is the end of the turn.
    /// </summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The events.</returns>
    private static async IAsyncEnumerable<PluginEvent> OneAsync(string text)
    {
        await Task.CompletedTask;
        yield return ChatEventMapper.Event(ChatEventNames.Message, text);
    }

    /// <summary>The frames of a turn, with a null each time none came for an interval; the read under way is kept, never restarted.</summary>
    /// <param name="frames">The frames.</param>
    /// <param name="interval">The longest silence.</param>
    /// <param name="ct">The stream's cancellation token.</param>
    /// <returns>The frames and the nulls.</returns>
    internal static async IAsyncEnumerable<SseFrame?> WithKeepAliveAsync(
        IAsyncEnumerable<SseFrame> frames, TimeSpan interval, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var reader = frames.GetAsyncEnumerator(ct);
        var next = reader.MoveNextAsync().AsTask();
        while (true)
        {
            // The delay takes no token: cancellation must surface through the read, since a reader cannot be disposed with a read under way.
            if (await Task.WhenAny(next, Task.Delay(interval)) != next)
            {
                yield return null;
                continue;
            }

            if (!await next)
            {
                yield break;
            }

            yield return reader.Current;
            next = reader.MoveNextAsync().AsTask();
        }
    }

    /// <summary>
    /// The turn, started when the host first reads the stream: asks innovayse-ai as the owner (a conversation it no
    /// longer knows is forgotten and the turn asked again without it), keeps the message once the AI took the turn, and
    /// maps the AI's events as they arrive, keeping the conversation and, at the end, the answer. A refusal before the
    /// turn is one sentence and keeps nothing, so the history never holds a request nobody answered. A failure during
    /// the turn ends it with its sentence in the reply, kept as the answer, so the history reads as a closed exchange.
    /// Every turn closes with a card read from the version's real state, kept in the history too because the chat block
    /// does not keep cards there, so a reload never leaves only the model's own words. The stream simply ends: the host
    /// and the chat block take that as the end of the turn.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="site">The site.</param>
    /// <param name="message">The customer's message, which the history keeps.</param>
    /// <param name="prompt">What the AI receives: the message, with a scoped turn's instructions around it.</param>
    /// <param name="ct">The token the host enumerates the stream with; it ends the turn when the caller leaves.</param>
    /// <returns>The chat block's events.</returns>
    private async IAsyncEnumerable<PluginEvent> TurnAsync(RouteContext route, SiteInfo site, string message, string prompt, [EnumeratorCancellation] CancellationToken ct)
    {
        var conversation = await route.Links.ConversationAsync(route.ServiceId, ct);
        var turn = await StartAsync(new ChatInstruction(route.Owner, site.Id, conversation, prompt, route.Language), ct);
        if (turn.Failure is { Code: UpstreamCodes.ConversationNotFound } && conversation is not null)
        {
            await route.Links.ForgetConversationAsync(route.ServiceId, ct);
            turn = await StartAsync(new ChatInstruction(route.Owner, site.Id, null, prompt, route.Language), ct);
        }

        if (turn.Failure is { } failure)
        {
            yield return ChatEventMapper.Event(ChatEventNames.Message, RefusalText(route, failure));
            yield break;
        }

        // Kept only now that the AI holds the turn: a message kept before a refusal would sit unanswered in the history.
        await route.Links.AppendChatAsync(route.ServiceId, ChatRoles.User, message, ct);

        // Until the stream keeps the answer, the history knows a turn is under way: innovayse-ai finishes it when the
        // reader leaves, and the history then reads the answer from there.
        await route.Links.SavePendingTurnAsync(route.ServiceId, new PendingTurn(site.LastVersionNumber), ct);
        var answer = new StringBuilder();
        decimal? charged = null;
        await foreach (var frame in WithKeepAliveAsync(turn.Frames!, KeepAliveInterval, ct).WithCancellation(ct))
        {
            if (frame is null)
            {
                yield return ChatEventMapper.Event(ChatEventNames.KeepAlive, string.Empty);
                continue;
            }

            charged = ChatEventMapper.ChargedOf(frame) ?? charged;
            var step = ChatEventMapper.Map(frame, route.Language);
            if (step.ConversationId is { } started)
            {
                await route.Links.SaveConversationAsync(route.ServiceId, started, ct);
            }

            if (step.ForgetConversation)
            {
                await route.Links.ForgetConversationAsync(route.ServiceId, ct);
            }

            answer.Append(step.Text);
            if (step.Event is { } shown)
            {
                yield return shown;
            }

            if (!step.IsDone)
            {
                continue;
            }

            if (step.Failure is { } sentence)
            {
                answer.Append(answer.Length == 0 ? sentence : PartSeparator + sentence);
                yield return ChatEventMapper.Event(PluginChatEvents.Issue, sentence);
            }

            var outcome = await _results.ReadAsync(site, route.Language, charged, ct);
            if (outcome.CorrectedStep is { } corrected)
            {
                yield return PluginEvent.FromJson(corrected, PluginChatEvents.Step);
            }

            if (outcome.Card is { } card)
            {
                answer.Append(answer.Length == 0 ? string.Empty : PartSeparator).Append(card.Title).Append(PartSeparator).Append(card.Text);
                yield return PluginEvent.FromJson(card, PluginChatEvents.Result);
            }

            // Once: a history read that settled this turn first has already kept its answer.
            if (answer.Length > 0)
            {
                await route.Links.AppendAnswerAsync(route.ServiceId, answer.ToString(), ct);
            }

            await route.Links.ForgetPendingTurnAsync(route.ServiceId, ct);

            // The turn is over; a done the AI may still send after its error would keep the answer twice.
            yield break;
        }
    }
}
