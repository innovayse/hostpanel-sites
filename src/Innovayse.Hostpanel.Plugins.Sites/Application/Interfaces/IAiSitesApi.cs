using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to the AI service with its service key: owners' credits, grants, partial revokes, pause and
/// resume, the streamed chat turn and the read of a conversation. Every call to that service goes through this port; a failure is an
/// <see cref="UpstreamException"/>.
/// </summary>
internal interface IAiSitesApi
{
    /// <summary>
    /// Checks that the service answers and takes the plugin's key, without reading or changing any owner's data: a status
    /// check must not look like a client.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The service refused the key, failed or did not answer in time.</exception>
    public Task CheckAccessAsync(CancellationToken ct);

    /// <summary>An owner's credits; zero for an owner that never bought any.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits.</returns>
    public Task<CreditsInfo> GetCreditsAsync(string ownerRef, CancellationToken ct);

    /// <summary>Grants an invoice's credits; a replay of the same purchase answers the same.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="credits">The credits.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="packageCode">The package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant.</returns>
    public Task<GrantInfo> GrantAsync(string ownerRef, decimal credits, string externalRef, string packageCode, CancellationToken ct);

    /// <summary>Takes back an invoice's credits up to a cumulative target.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="refundedCredits">The credits that should have been taken back in total.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant after it.</returns>
    public Task<GrantInfo> RevokeAsync(string ownerRef, string externalRef, decimal refundedCredits, CancellationToken ct);

    /// <summary>One purchase of an owner, or null when the owner has none under that reference.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The invoice reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant, or null.</returns>
    public Task<GrantInfo?> GetGrantAsync(string ownerRef, string externalRef, CancellationToken ct);

    /// <summary>Pauses an owner after a lapsed renewal.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The lapsed invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task PauseAsync(string ownerRef, string externalRef, CancellationToken ct);

    /// <summary>Resumes an owner after a payment.</summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="externalRef">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ResumeAsync(string ownerRef, string externalRef, CancellationToken ct);

    /// <summary>
    /// Starts a chat turn: the frames as they arrive, or the refusal that came before any. Call it from where the frames
    /// are read, so the turn starts only when someone reads it.
    /// </summary>
    /// <param name="request">The turn.</param>
    /// <param name="ct">Cancels the turn, while starting and while its frames are read.</param>
    /// <returns>The turn.</returns>
    /// <exception cref="UpstreamException">The service could not be reached.</exception>
    public Task<ChatTurn> StartChatAsync(ChatInstruction request, CancellationToken ct);

    /// <summary>
    /// A conversation of an owner's site: whether a turn still runs and its messages. Null when the AI service does not know
    /// it for that owner and site, or is older than the route (404 or 405).
    /// </summary>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The conversation, or null.</returns>
    /// <exception cref="UpstreamException">The AI service refused otherwise, failed or did not answer in time.</exception>
    public Task<ConversationInfo?> GetConversationAsync(string ownerRef, Guid siteId, Guid conversationId, CancellationToken ct);

    /// <summary>
    /// Turns a clip recorded at the chat's microphone into text. Nothing is charged and the clip is not kept. Held to its
    /// own limit (<see cref="VoiceClip.TranscriptionLimit"/>), since speech recognition can take far longer than a call.
    /// </summary>
    /// <param name="clip">The recording.</param>
    /// <param name="language">
    /// The reader's language (the panel's), sent as the spoken language so a short clip is not heard as another one; a
    /// value that is not a language code is left out and the model detects the language.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The text; empty when nothing was said.</returns>
    /// <exception cref="UpstreamException">The AI service refused, failed or did not answer in time.</exception>
    public Task<string> TranscribeAsync(VoiceClip clip, string? language, CancellationToken ct);
}
