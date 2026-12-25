using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The calls the plugin makes to the <c>/v1/key/sites</c> routes of the AI service, each with the key of the client it is
/// for (<c>X-AI-Key</c>), so that client's credits pay: the key check, the streamed chat turn and the read of a conversation.
/// The plugin holds no key of its own for this service. The chat's start is held to the call timeout and its stream to the
/// same limit per silence, never to a total, so a long turn survives.
/// </summary>
internal sealed class AiSitesApi : UpstreamClient, IAiSitesApi
{
    /// <summary>The named client.</summary>
    public const string ClientName = "innovayse-ai";

    /// <summary>The header a client's AI key goes in.</summary>
    private const string AiKeyHeader = "X-AI-Key";

    /// <summary>The streamed chat turn.</summary>
    private const string ChatRoute = "v1/key/sites/chat";

    /// <summary>The conversations of sites; one is below it.</summary>
    private const string ConversationsRoute = "v1/key/sites/conversations";

    /// <summary>The media type of a chat stream; any other answer to a turn is not the contract.</summary>
    private const string EventStreamMediaType = "text/event-stream";

    /// <summary>The owner of the reachability check; an owner prefix never holds a dash, so no client has it.</summary>
    private const string ProbeOwner = "status-check:probe";

    /// <summary>The clock the chat stream's idle limit is measured on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="AiSitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">The AI service: its address and the call time limit; it has no key of the plugin's.</param>
    /// <param name="time">The clock the chat stream's idle limit runs on.</param>
    public AiSitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint, TimeProvider time)
        : base(clients, endpoint)
    {
        _time = time;
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => AiKeyHeader;

    /// <summary>
    /// Reads a conversation under a reserved owner without a key. The key routes answer 401 to that; any other answer means
    /// the address is not the AI service, or the service is failing.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The service did not answer 401.</exception>
    public async Task CheckAccessAsync(CancellationToken ct)
    {
        try
        {
            await SendAsync<object>(HttpMethod.Get, ConversationPath(ProbeOwner, Guid.NewGuid(), Guid.NewGuid()), null, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Unauthorized)
        {
            return;
        }

        throw new UpstreamException(Name, UpstreamErrorCodes.MalformedResponse, 0);
    }

    /// <summary>
    /// Reads a random conversation of a random site with the key: 404 means the service took the key, 401 or 403 that it
    /// refused it, and anything else that it could not be checked.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict.</returns>
    public async Task<AiKeyVerdict> CheckKeyAsync(AiApiKey key, string ownerRef, CancellationToken ct)
    {
        try
        {
            await SendAsync<object>(HttpMethod.Get, ConversationPath(ownerRef, Guid.NewGuid(), Guid.NewGuid()), null, ct, key.Value);
            return AiKeyVerdict.Unchecked;
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return AiKeyVerdict.Taken;
        }
        catch (UpstreamException ex) when (ex.Status is (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden)
        {
            return new AiKeyVerdict(false, ex.Code, ex.Status);
        }
        catch (UpstreamException)
        {
            return AiKeyVerdict.Unchecked;
        }
    }

    /// <summary>
    /// A conversation of an owner's site; null for 404 (unknown to that owner and site) and 405 (an older AI service
    /// without the route), so the caller keeps its own history as it is.
    /// </summary>
    /// <param name="key">The key of the site's owner.</param>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The conversation, or null.</returns>
    /// <exception cref="UpstreamException">The AI service refused otherwise, failed or did not answer in time.</exception>
    public async Task<ConversationInfo?> GetConversationAsync(
        AiApiKey key, string ownerRef, Guid siteId, Guid conversationId, CancellationToken ct)
    {
        try
        {
            return await SendForAsync<ConversationInfo>(
                HttpMethod.Get, ConversationPath(ownerRef, siteId, conversationId), null, ct, key.Value);
        }
        catch (UpstreamException ex) when (ex.Status is (int)HttpStatusCode.NotFound or (int)HttpStatusCode.MethodNotAllowed)
        {
            return null;
        }
    }

    /// <summary>
    /// Starts a chat turn: the frames as they arrive, or the refusal that came before any. Call it from where the frames
    /// are read, so the turn starts only when someone reads it. The headers must arrive within the call timeout; after
    /// that the stream is held only to the same limit per silence (see <see cref="SseReader"/>).
    /// </summary>
    /// <param name="key">The key of the site's owner.</param>
    /// <param name="request">The turn.</param>
    /// <param name="ct">Cancels the turn, while starting and while its frames are read.</param>
    /// <returns>The turn.</returns>
    /// <exception cref="UpstreamException">The AI service could not be reached or did not start the turn in time.</exception>
    public async Task<ChatTurn> StartChatAsync(AiApiKey key, ChatInstruction request, CancellationToken ct)
    {
        // The start's own token: it bounds the wait for the headers and for a refusal's body, and is disposed before
        // the frames are read, so it can never cut a stream that is still talking.
        // Its limit runs on the same clock as the stream's idle limit, so one clock decides both.
        using var startLimit = new CancellationTokenSource(Endpoint.Timeout, _time);
        using var start = CancellationTokenSource.CreateLinkedTokenSource(ct, startLimit.Token);
        HttpResponseMessage? response = null;
        try
        {
            response = await SendRawAsync(
                HttpMethod.Post, ChatRoute, request.ToBody(), HttpCompletionOption.ResponseHeadersRead, start.Token, key.Value);
            if (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == EventStreamMediaType)
            {
                var streaming = response;
                response = null;
                return new ChatTurn(ReadFramesAsync(streaming, ct), null);
            }

            var code = response.IsSuccessStatusCode
                ? UpstreamErrorCodes.MalformedResponse
                : await CodeOfAsync(response, start.Token);
            var message = string.Create(CultureInfo.InvariantCulture, $"{Name} refused the turn: {code}.");
            return new ChatTurn(null, new ChatFailure(code, (int)response.StatusCode, message));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpstreamException(Name, UpstreamErrorCodes.Timeout, 0, isTimeout: true);
        }
        catch (HttpRequestException ex)
        {
            throw Unreachable(ex);
        }
        finally
        {
            // Null once the stream was handed to the reader, which disposes it at the end of the turn.
            response?.Dispose();
        }
    }

    /// <summary>The path of one conversation of an owner's site.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <returns>The path and query.</returns>
    private static string ConversationPath(string ownerRef, Guid siteId, Guid conversationId) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ConversationsRoute}/{conversationId}?ownerRef={Uri.EscapeDataString(OwnerRef.Normalize(ownerRef))}&siteId={siteId}");

    /// <summary>Reads the frames of a stream lazily, one event at a time, and disposes the response at the end.</summary>
    /// <param name="response">The streaming response.</param>
    /// <param name="ct">Cancellation token, which ends the turn.</param>
    /// <returns>The frames.</returns>
    private async IAsyncEnumerable<SseFrame> ReadFramesAsync(
        HttpResponseMessage response, [EnumeratorCancellation] CancellationToken ct)
    {
        using (response)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            await foreach (var frame in SseReader.ReadAsync(stream, Endpoint.Timeout, _time, ct))
            {
                yield return frame;
            }
        }
    }
}
