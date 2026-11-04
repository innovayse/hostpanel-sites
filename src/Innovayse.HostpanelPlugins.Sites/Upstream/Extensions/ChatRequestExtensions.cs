using Innovayse.HostpanelPlugins.Sites.Owners;

namespace Innovayse.HostpanelPlugins.Sites.Upstream.Extensions;

/// <summary>Maps a <see cref="ChatRequest"/> to the body innovayse-ai takes.</summary>
internal static class ChatRequestExtensions
{
    /// <summary>The wire body of a turn, with the owner normalised.</summary>
    /// <param name="request">The turn.</param>
    /// <returns>The body.</returns>
    public static ChatBody ToBody(this ChatRequest request) => new(
        OwnerRef.Normalize(request.OwnerRef),
        request.SiteId,
        request.ConversationId,
        request.Message,
        request.Locale);
}
