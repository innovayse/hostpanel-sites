using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using Microsoft.Extensions.Logging;

namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>
/// The chat of a site: a message goes to innovayse-ai as the client's owner and the answer streams back event by event
/// (nothing is buffered, and the caller's disconnect cancels the turn); the history and a new conversation.
/// </summary>
internal sealed class ChatRoutes
{
    /// <summary>The AI tool that puts a version on the stage address.</summary>
    private const string StageTool = "deploy_stage";

    /// <summary>The longest message.</summary>
    public const int MaxMessageLength = 8000;

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-ai.</summary>
    private readonly AiSitesApi _ai;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _sites;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ChatRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="sites">Reads the site behind the service.</param>
    /// <param name="logger">Logger.</param>
    public ChatRoutes(PluginSettings settings, AiSitesApi ai, SiteRoutes sites, ILogger logger)
    {
        _settings = settings;
        _ai = ai;
        _sites = sites;
        _logger = logger;
    }

    /// <summary>
    /// Sends a message. A refusal before the turn (no site, no credits, paused, suspended hosting) is a one-event stream
    /// the chat block shows; the message is kept in the history first.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">The request's cancellation token, which also ends the turn.</param>
    /// <returns>The stream, or 400 for a missing or too long message.</returns>
    public async Task<PluginReply> SendAsync(RouteContext route, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(route);
        var body = await route.BodyAsync(ct);
        var message = body is { } json && json.TryGetProperty("message", out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : string.Empty;
        if (message.Length is 0 or > MaxMessageLength)
        {
            return route.Problem(HttpStatusCode.BadRequest, "chat.badMessage", MaxMessageLength);
        }

        if (!route.Services.ProdIsActive)
        {
            return One(Texts.Get("site.suspended", route.Language));
        }

        var (site, problem) = await _sites.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? One(Texts.Get("chat.noSite", route.Language));
        }

        if (!route.Services.HasActiveCredits)
        {
            return One(Texts.Get("chat.orderCredits", route.Language, _settings.OrderUrl?.ToString() ?? string.Empty));
        }

        await route.Links.AppendChatAsync(route.ServiceId, "user", message, ct);
        var conversation = await route.Links.ConversationAsync(route.ServiceId, ct);
        var turn = await _ai.StartChatAsync(new ChatRequest(route.Owner, site.Id, conversation, message, route.Language), ct);
        if (turn.Failure is { Code: "CONVERSATION_NOT_FOUND" } && conversation is not null)
        {
            await route.Links.ForgetConversationAsync(route.ServiceId, ct);
            turn = await _ai.StartChatAsync(new ChatRequest(route.Owner, site.Id, null, message, route.Language), ct);
        }

        if (turn.Failure is { } failure)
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
            if (failure.Code == "BUDGET_EXCEEDED" && _settings.OrderUrl is { } order)
            {
                text = $"{text} {order}";
            }

            return One(text);
        }

        return new PluginStreamReply(StreamAsync(route, turn.Frames!, _sites.Url(site.Stage), ct));
    }

    /// <summary>The kept chat history.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The messages, oldest first.</returns>
    public async Task<PluginReply> HistoryAsync(RouteContext route, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(route);
        return RouteContext.Ok(await route.Links.ChatAsync(route.ServiceId, ct));
    }

    /// <summary>Starts a new conversation: the AI forgets this one and the history is cleared.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence.</returns>
    public async Task<PluginReply> ResetAsync(RouteContext route, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(route);
        await route.Links.ResetChatAsync(route.ServiceId, ct);
        return RouteContext.Ok(new { message = Texts.Get("chat.reset", route.Language) });
    }

    /// <summary>A stream of one error event, which the chat block shows.</summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The reply.</returns>
    private static PluginStreamReply One(string text) => new(OneAsync(text));

    /// <summary>Yields one error event.</summary>
    /// <param name="text">The sentence.</param>
    /// <returns>The events.</returns>
    private static async IAsyncEnumerable<PluginEvent> OneAsync(string text)
    {
        await Task.CompletedTask;
        yield return ChatEventMapper.Event("error", text);
    }

    /// <summary>
    /// Maps the AI's events as they arrive, keeps the conversation and, at the end, the answer. A turn whose
    /// <c>deploy_stage</c> step worked offers the stage address as a <c>link</c> just before it ends.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="frames">The AI's events.</param>
    /// <param name="stageUrl">The site's stage address, or null when it has none.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The chat block's events.</returns>
    private async IAsyncEnumerable<PluginEvent> StreamAsync(RouteContext route, IAsyncEnumerable<SseFrame> frames, string? stageUrl, [EnumeratorCancellation] CancellationToken ct)
    {
        var answer = new StringBuilder();
        var lastTool = (string?)null;
        var staged = false;
        await foreach (var frame in frames.WithCancellation(ct))
        {
            var step = ChatEventMapper.Map(frame, route.Language);
            if (ChatEventMapper.ToolOf(frame) is { } tool)
            {
                lastTool = tool;
            }
            else if (ChatEventMapper.IsSuccessfulResult(frame) && lastTool == StageTool)
            {
                staged = true;
            }

            if (step.IsDone && staged && stageUrl is not null)
            {
                yield return new PluginEvent("link", JsonSerializer.SerializeToElement(new { text = Texts.Get("chat.openPreview", route.Language), url = stageUrl }));
            }

            if (step.ConversationId is { } conversation)
            {
                await route.Links.SaveConversationAsync(route.ServiceId, conversation, ct);
            }

            if (step.ForgetConversation)
            {
                await route.Links.ForgetConversationAsync(route.ServiceId, ct);
            }

            answer.Append(step.Text);
            if (step.IsDone && answer.Length > 0)
            {
                await route.Links.AppendChatAsync(route.ServiceId, "assistant", answer.ToString(), ct);
            }

            if (step.Event is { } shown)
            {
                yield return shown;
            }
        }
    }
}
