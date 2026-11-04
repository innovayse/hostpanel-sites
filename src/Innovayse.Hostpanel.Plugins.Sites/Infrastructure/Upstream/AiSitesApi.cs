using System.Net;
using System.Runtime.CompilerServices;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The innovayse-ai <c>/internal/sites</c> calls the plugin makes with its service key (<c>X-Service-Key</c>, Sites
/// scope): owners' credits, grants, partial revokes, pause and resume, and the streamed chat turn. The chat is held only
/// to the caller's cancellation, never to the call timeout, so a long turn survives.
/// </summary>
internal sealed class AiSitesApi : UpstreamClient, IAiSitesApi
{
    /// <summary>The named client.</summary>
    public const string ClientName = "innovayse-ai";

    /// <summary>Initializes a new instance of the <see cref="AiSitesApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">innovayse-ai.</param>
    public AiSitesApi(IHttpClientFactory clients, UpstreamEndpoint endpoint)
        : base(clients, endpoint)
    {
    }

    /// <inheritdoc />
    protected override string Name => ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => "X-Service-Key";

    /// <summary>An owner's credits; zero for an owner that never bought any.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits.</returns>
    public async Task<CreditsInfo> GetCreditsAsync(string ownerRef, CancellationToken ct) =>
        (await SendAsync<CreditsInfo>(HttpMethod.Get, $"internal/sites/credits/{Owner(ownerRef)}", null, ct))!;

    /// <summary>Grants an invoice's credits; a replay of the same purchase answers the same.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="credits">The credits.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="packageCode">The package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant.</returns>
    public async Task<GrantInfo> GrantAsync(string ownerRef, decimal credits, string externalRef, string packageCode, CancellationToken ct) =>
        (await SendAsync<GrantInfo>(
            HttpMethod.Post, "internal/sites/credits/grant", new { ownerRef = OwnerRef.Normalize(ownerRef), credits, externalRef, packageCode }, ct))!;

    /// <summary>Takes back an invoice's credits up to a cumulative target.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="refundedCredits">The credits that should have been taken back in total.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant after it.</returns>
    public async Task<GrantInfo> RevokeAsync(string ownerRef, string externalRef, decimal refundedCredits, CancellationToken ct) =>
        (await SendAsync<GrantInfo>(
            HttpMethod.Post, "internal/sites/credits/revoke", new { ownerRef = OwnerRef.Normalize(ownerRef), externalRef, refundedCredits }, ct))!;

    /// <summary>One purchase of an owner, or null when the owner has none under that reference.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant, or null.</returns>
    public async Task<GrantInfo?> GetGrantAsync(string ownerRef, string externalRef, CancellationToken ct)
    {
        try
        {
            return await SendAsync<GrantInfo>(
                HttpMethod.Get, $"internal/sites/credits/{Owner(ownerRef)}/grants/{Uri.EscapeDataString(externalRef)}", null, ct);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Pauses an owner after a lapsed renewal.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The lapsed invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task PauseAsync(string ownerRef, string externalRef, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, "internal/sites/owners/pause", new { ownerRef = OwnerRef.Normalize(ownerRef), externalRef }, ct);

    /// <summary>Resumes an owner after a payment.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ResumeAsync(string ownerRef, string externalRef, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, "internal/sites/owners/resume", new { ownerRef = OwnerRef.Normalize(ownerRef), externalRef }, ct);

    /// <summary>
    /// Starts a chat turn: the frames as they arrive, or the refusal that came before any. Call it from where the frames
    /// are read, so the turn starts only when someone reads it.
    /// </summary>
    /// <param name="request">The turn.</param>
    /// <param name="ct">Cancels the turn, while starting and while its frames are read.</param>
    /// <returns>The turn.</returns>
    /// <exception cref="UpstreamException">innovayse-ai could not be reached.</exception>
    public async Task<ChatTurn> StartChatAsync(ChatInstruction request, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await SendRawAsync(
                HttpMethod.Post,
                "internal/sites/chat",
                new
                {
                    ownerRef = OwnerRef.Normalize(request.OwnerRef),
                    siteId = request.SiteId,
                    conversationId = request.ConversationId,
                    message = request.Message,
                    locale = request.Locale,
                },
                HttpCompletionOption.ResponseHeadersRead,
                ct);
        }
        catch (HttpRequestException)
        {
            throw new UpstreamException(Name, "UNREACHABLE", 0);
        }

        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "text/event-stream")
        {
            using (response)
            {
                var code = response.IsSuccessStatusCode ? "MALFORMED_RESPONSE" : await CodeOfAsync(response, ct);
                return new ChatTurn(null, new ChatFailure(code, (int)response.StatusCode, $"{Name} refused the turn: {code}."));
            }
        }

        return new ChatTurn(ReadFramesAsync(response, ct), null);
    }

    /// <summary>Reads the frames of a stream lazily, one event at a time, and disposes the response at the end.</summary>
    /// <param name="response">The streaming response.</param>
    /// <param name="ct">Cancellation token, which ends the turn.</param>
    /// <returns>The frames.</returns>
    private static async IAsyncEnumerable<SseFrame> ReadFramesAsync(HttpResponseMessage response, [EnumeratorCancellation] CancellationToken ct)
    {
        using (response)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            await foreach (var frame in SseReader.ReadAsync(stream, ct))
            {
                yield return frame;
            }
        }
    }

    /// <summary>An owner reference as a path segment.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <returns>The normalised, escaped reference.</returns>
    private static string Owner(string ownerRef) => Uri.EscapeDataString(OwnerRef.Normalize(ownerRef)).Replace("%3A", ":", StringComparison.Ordinal);
}
