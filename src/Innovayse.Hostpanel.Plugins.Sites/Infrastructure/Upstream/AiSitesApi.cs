using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The calls the plugin makes to the <c>/internal/sites</c> routes of the AI service with its service key (<c>X-Service-Key</c>, Sites
/// scope): owners' credits, grants, partial revokes, pause and resume, the streamed chat turn and the read of a conversation. The chat's start is
/// held to the call timeout and its stream to the same limit per silence, never to a total, so a long turn survives.
/// </summary>
internal sealed class AiSitesApi : UpstreamClient, IAiSitesApi
{
    /// <summary>The named client.</summary>
    public const string ClientName = "innovayse-ai";

    /// <summary>The header the service key goes in.</summary>
    private const string ServiceKeyHeader = "X-Service-Key";

    /// <summary>The credits of owners; an owner's are below it.</summary>
    private const string CreditsRoute = "internal/sites/credits";

    /// <summary>The grant of an invoice's credits.</summary>
    private const string GrantRoute = "internal/sites/credits/grant";

    /// <summary>The partial take-back of an invoice's credits.</summary>
    private const string RevokeRoute = "internal/sites/credits/revoke";

    /// <summary>The pause of an owner after a lapsed renewal.</summary>
    private const string PauseRoute = "internal/sites/owners/pause";

    /// <summary>The resume of an owner after a payment.</summary>
    private const string ResumeRoute = "internal/sites/owners/resume";

    /// <summary>The streamed chat turn.</summary>
    private const string ChatRoute = "internal/sites/chat";

    /// <summary>The conversations of sites; one is below it.</summary>
    private const string ConversationsRoute = "internal/sites/conversations";

    /// <summary>The header the operator's AI key goes in, on the key routes, instead of the service key.</summary>
    private const string AiKeyHeader = "X-AI-Key";

    /// <summary>The prefix of the routes that take an AI key; the service answers them for the key's organization.</summary>
    private const string KeyRoutes = "v1/key/sites/";

    /// <summary>The streamed chat turn, paid with an AI key.</summary>
    private const string KeyChatRoute = KeyRoutes + "chat";

    /// <summary>The conversations of sites read with an AI key; one is below it.</summary>
    private const string KeyConversationsRoute = KeyRoutes + "conversations";

    /// <summary>The speech recognition of a clip from the builder's microphone.</summary>
    private const string TranscriptionsRoute = "internal/sites/transcriptions";

    /// <summary>The speech recognition, paid with an AI key (it charges nothing either way).</summary>
    private const string KeyTranscriptionsRoute = KeyRoutes + "transcriptions";

    /// <summary>The media type of a chat stream; any other answer to a turn is not the contract.</summary>
    private const string EventStreamMediaType = "text/event-stream";

    /// <summary>The escaped form of the colon in an owner reference.</summary>
    private const string EscapedColon = "%3A";

    /// <summary>The colon, which the AI service routes take unescaped in an owner reference.</summary>
    private const string Colon = ":";

    /// <summary>The owner of the key check; an owner prefix never holds a dash, so no client has it.</summary>
    private const string ProbeOwner = "status-check:probe";

    /// <summary>The purchase the key check looks up.</summary>
    private const string ProbePurchase = "status-check";

    /// <summary>The clock the chat stream's idle limit is measured on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="AiSitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">The AI service: its address, the service key and the call time limit.</param>
    /// <param name="time">The clock the chat stream's idle limit runs on.</param>
    public AiSitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint, TimeProvider time)
        : base(clients, endpoint)
    {
        _time = time;
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => ServiceKeyHeader;

    /// <summary>
    /// Gets whether the operator set an AI key. Then the chat and the conversation reads go to the key routes and spend the
    /// key organization's credits; every other call, and every call without a key, goes as before with the service key.
    /// </summary>
    private bool KeyMode => Endpoint.AiKey is not null;

    /// <summary>The key routes carry the AI key and no service key; every other route carries the service key.</summary>
    /// <param name="request">The request being built.</param>
    /// <param name="path">The path and query, relative to the base address.</param>
    protected override void Authenticate(HttpRequestMessage request, string path)
    {
        if (Endpoint.AiKey is { } key && path.StartsWith(KeyRoutes, StringComparison.Ordinal))
        {
            request.Headers.Add(AiKeyHeader, key);
            return;
        }

        base.Authenticate(request, path);
    }

    /// <summary>
    /// Checks the service key with a lookup of a purchase under a reserved owner that no client can have (an owner prefix
    /// never holds a dash). The service answers 404 for it, which reads no balance and creates nothing; only a refused
    /// key, a failure or silence is an error.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The AI service refused the key, failed or did not answer in time.</exception>
    public async Task CheckAccessAsync(CancellationToken ct) => _ = await GetGrantAsync(ProbeOwner, ProbePurchase, ct);

    /// <summary>An owner's credits; zero for an owner that never bought any.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task<CreditsInfo> GetCreditsAsync(string ownerRef, CancellationToken ct) =>
        SendForAsync<CreditsInfo>(HttpMethod.Get, OwnerCreditsPath(ownerRef), null, ct);

    /// <summary>Grants an invoice's credits; a replay of the same purchase answers the same.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="credits">The credits the invoice bought.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="packageCode">The credit package sold.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task<GrantInfo> GrantAsync(
        string ownerRef, decimal credits, string externalRef, string packageCode, CancellationToken ct) =>
        SendForAsync<GrantInfo>(
            HttpMethod.Post,
            GrantRoute,
            new GrantBody(OwnerRef.Normalize(ownerRef), credits, externalRef, packageCode),
            ct);

    /// <summary>Takes back an invoice's credits up to a cumulative target.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="refundedCredits">The credits that should have been taken back in total.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant after it.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task<GrantInfo> RevokeAsync(
        string ownerRef, string externalRef, decimal refundedCredits, CancellationToken ct) =>
        SendForAsync<GrantInfo>(
            HttpMethod.Post,
            RevokeRoute,
            new RevokeBody(OwnerRef.Normalize(ownerRef), externalRef, refundedCredits),
            ct);

    /// <summary>One purchase of an owner, or null when the owner has none under that reference.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant, or null.</returns>
    /// <exception cref="UpstreamException">The AI service refused (other than 404), failed or timed out.</exception>
    public async Task<GrantInfo?> GetGrantAsync(string ownerRef, string externalRef, CancellationToken ct)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{OwnerCreditsPath(ownerRef)}/grants/{Uri.EscapeDataString(externalRef)}");
        try
        {
            return await SendForAsync<GrantInfo>(HttpMethod.Get, path, null, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Pauses an owner after a lapsed renewal.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="externalRef">The lapsed invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task PauseAsync(string ownerRef, string externalRef, CancellationToken ct) =>
        SendAsync<object>(
            HttpMethod.Post, PauseRoute, new OwnerInvoiceBody(OwnerRef.Normalize(ownerRef), externalRef), ct);

    /// <summary>Resumes an owner after a payment.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="externalRef">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task ResumeAsync(string ownerRef, string externalRef, CancellationToken ct) =>
        SendAsync<object>(
            HttpMethod.Post, ResumeRoute, new OwnerInvoiceBody(OwnerRef.Normalize(ownerRef), externalRef), ct);

    /// <summary>
    /// A conversation of an owner's site; null for 404 (unknown to that owner and site) and 405 (an older AI service
    /// without the route), so the caller keeps its own history as it is.
    /// </summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The conversation, or null.</returns>
    /// <exception cref="UpstreamException">The AI service refused otherwise, failed or did not answer in time.</exception>
    public async Task<ConversationInfo?> GetConversationAsync(string ownerRef, Guid siteId, Guid conversationId, CancellationToken ct)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"{(KeyMode ? KeyConversationsRoute : ConversationsRoute)}/{conversationId}?ownerRef={Uri.EscapeDataString(OwnerRef.Normalize(ownerRef))}&siteId={siteId}");
        try
        {
            return await SendForAsync<ConversationInfo>(HttpMethod.Get, path, null, ct);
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
    /// <param name="request">The turn.</param>
    /// <param name="ct">Cancels the turn, while starting and while its frames are read.</param>
    /// <returns>The turn.</returns>
    /// <exception cref="UpstreamException">The AI service could not be reached or did not start the turn in time.</exception>
    public async Task<ChatTurn> StartChatAsync(ChatInstruction request, CancellationToken ct)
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
                HttpMethod.Post, KeyMode ? KeyChatRoute : ChatRoute, request.ToBody(), HttpCompletionOption.ResponseHeadersRead, start.Token);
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

    /// <inheritdoc />
    public async Task<string> TranscribeAsync(VoiceClip clip, string? language, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var audio = new ByteArrayContent(clip.Audio);
        audio.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(clip.MediaType);
        form.Add(audio, "file", clip.FileName);
        if (VoiceClip.SpokenLanguage(language) is { } spoken)
        {
            form.Add(new StringContent(spoken), "language");
        }

        var answer = await PostContentForAsync<TranscriptionAnswer>(
            KeyMode ? KeyTranscriptionsRoute : TranscriptionsRoute, form, VoiceClip.TranscriptionLimit, ct);
        return answer.Text?.Trim() ?? string.Empty;
    }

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

    /// <summary>The credits path of an owner.</summary>
    /// <param name="ownerRef">The owner reference.</param>
    /// <returns>The path, e.g. <c>internal/sites/credits/hp1:abc</c>.</returns>
    private static string OwnerCreditsPath(string ownerRef) =>
        string.Create(CultureInfo.InvariantCulture, $"{CreditsRoute}/{Owner(ownerRef)}");

    /// <summary>An owner reference as a path segment.</summary>
    /// <param name="ownerRef">The owner reference.</param>
    /// <returns>The normalised, escaped reference, its colon left as is.</returns>
    private static string Owner(string ownerRef) =>
        Uri.EscapeDataString(OwnerRef.Normalize(ownerRef)).Replace(EscapedColon, Colon, StringComparison.Ordinal);

    /// <summary>The AI service's answer to a clip.</summary>
    /// <param name="Text">What was said.</param>
    private sealed record TranscriptionAnswer(string? Text);
}
