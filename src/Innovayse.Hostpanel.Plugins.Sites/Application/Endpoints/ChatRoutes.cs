using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// The chat of a site: a message goes to innovayse-ai as the client's owner and the answer streams back event by event
/// (nothing is buffered, and the caller's disconnect, which the host signals on the stream's enumerator, cancels the turn); the history and a new conversation.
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

    /// <summary>What separates a failure sentence from the partial answer written before it.</summary>
    private const string FailureSeparator = "\n\n";

    /// <summary>The longest message.</summary>
    public const int MaxMessageLength = 8000;

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-ai.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _sites;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ChatRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="sites">Reads the site behind the service.</param>
    /// <param name="logger">Logger.</param>
    public ChatRoutes(PluginSettings settings, IAiSitesApi ai, SiteRoutes sites, ILogger logger)
    {
        _settings = settings;
        _ai = ai;
        _sites = sites;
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

        return PluginReply.Stream(TurnAsync(route, site, message, CancellationToken.None));
    }

    /// <summary>The kept chat history.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The messages, oldest first.</returns>
    public async Task<PluginReply> HistoryAsync(RouteContext route, CancellationToken ct)
    {
        return RouteContext.Ok(await route.Links.ChatAsync(route.ServiceId, ct));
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

    /// <summary>
    /// The event that writes a failure sentence into the reply: the whole reply when nothing was written yet, otherwise
    /// a paragraph after the partial answer, which stays on screen.
    /// </summary>
    /// <param name="answer">What the reply already holds.</param>
    /// <param name="sentence">The failure sentence.</param>
    /// <returns>The event, and the text it adds to the answer as the history keeps it.</returns>
    private static (PluginEvent Event, string Text) FailureEvent(StringBuilder answer, string sentence)
    {
        if (answer.Length == 0)
        {
            return (ChatEventMapper.Event(ChatEventNames.Message, sentence), sentence);
        }

        var paragraph = FailureSeparator + sentence;
        return (ChatEventMapper.Event(ChatEventNames.Delta, paragraph), paragraph);
    }

    /// <summary>
    /// The turn, started when the host first reads the stream: asks innovayse-ai as the owner (a conversation it no
    /// longer knows is forgotten and the turn asked again without it), keeps the message once the AI took the turn, and
    /// maps the AI's events as they arrive, keeping the conversation and, at the end, the answer. A refusal before the
    /// turn is one sentence and keeps nothing, so the history never holds a request nobody answered. A failure during
    /// the turn ends it with its sentence in the reply, kept as the answer, so the history reads as a closed exchange.
    /// A turn whose <c>deploy_stage</c> step worked offers the stage address as a <c>link</c> just before it ends. The
    /// stream simply ends: the host and the chat block take that as the end of the turn.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="site">The site.</param>
    /// <param name="message">The message.</param>
    /// <param name="ct">The token the host enumerates the stream with; it ends the turn when the caller leaves.</param>
    /// <returns>The chat block's events.</returns>
    private async IAsyncEnumerable<PluginEvent> TurnAsync(RouteContext route, SiteInfo site, string message, [EnumeratorCancellation] CancellationToken ct)
    {
        var conversation = await route.Links.ConversationAsync(route.ServiceId, ct);
        var turn = await StartAsync(new ChatInstruction(route.Owner, site.Id, conversation, message, route.Language), ct);
        if (turn.Failure is { Code: UpstreamCodes.ConversationNotFound } && conversation is not null)
        {
            await route.Links.ForgetConversationAsync(route.ServiceId, ct);
            turn = await StartAsync(new ChatInstruction(route.Owner, site.Id, null, message, route.Language), ct);
        }

        if (turn.Failure is { } failure)
        {
            yield return ChatEventMapper.Event(ChatEventNames.Message, RefusalText(route, failure));
            yield break;
        }

        // Kept only now that the AI holds the turn: a message kept before a refusal would sit unanswered in the history.
        await route.Links.AppendChatAsync(route.ServiceId, ChatRoles.User, message, ct);
        var stageUrl = _sites.Url(site.Stage);
        var answer = new StringBuilder();
        var lastTool = (string?)null;
        var staged = false;
        await foreach (var frame in turn.Frames!.WithCancellation(ct))
        {
            var step = ChatEventMapper.Map(frame, route.Language);
            if (ChatEventMapper.ToolOf(frame) is { } tool)
            {
                lastTool = tool;
            }
            else if (ChatEventMapper.IsSuccessfulResult(frame) && lastTool == AiToolNames.DeployStage)
            {
                staged = true;
            }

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
                var (failed, text) = FailureEvent(answer, sentence);
                answer.Append(text);
                yield return failed;
            }
            else if (staged && stageUrl is not null)
            {
                yield return PluginEvent.FromJson(new ChatLinkView(Texts.Get(TextKeys.ChatOpenPreview, route.Language), stageUrl), ChatEventNames.Link);
            }

            if (answer.Length > 0)
            {
                await route.Links.AppendChatAsync(route.ServiceId, ChatRoles.Assistant, answer.ToString(), ct);
            }

            // The turn is over; a done the AI may still send after its error would keep the answer twice.
            yield break;
        }
    }
}
