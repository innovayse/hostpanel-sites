using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to the AI service's key routes: the streamed chat turn and the
/// read of a conversation, with the owner's panel key, for one client's owner. Every call of these goes through this port;
/// a failure is an <see cref="UpstreamException"/>.
/// </summary>
internal interface IAiSitesApi
{
    /// <summary>Checks that the service answers its key routes, without a key and without reading any data.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The service failed, did not answer in time or is not the AI service.</exception>
    public Task CheckAccessAsync(CancellationToken ct);

    /// <summary>
    /// Starts a chat turn: the frames as they arrive, or the refusal that came before any. Call it from where the frames
    /// are read, so the turn starts only when someone reads it.
    /// </summary>
    /// <param name="key">The owner's panel key; the credits of the request's owner pay.</param>
    /// <param name="request">The turn.</param>
    /// <param name="ct">Cancels the turn, while starting and while its frames are read.</param>
    /// <returns>The turn.</returns>
    /// <exception cref="UpstreamException">The service could not be reached.</exception>
    public Task<ChatTurn> StartChatAsync(AiApiKey key, ChatInstruction request, CancellationToken ct);

    /// <summary>
    /// A conversation of an owner's site: whether a turn still runs and its messages. Null when the AI service does not know
    /// it for that owner and site, or is older than the route (404 or 405).
    /// </summary>
    /// <param name="key">The owner's panel key.</param>
    /// <param name="ownerRef">The owner.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The conversation, or null.</returns>
    /// <exception cref="UpstreamException">The AI service refused otherwise, failed or did not answer in time.</exception>
    public Task<ConversationInfo?> GetConversationAsync(AiApiKey key, string ownerRef, Guid siteId, Guid conversationId, CancellationToken ct);
}
