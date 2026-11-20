using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

/// <summary>Maps a <see cref="ChatInstruction"/> to the body the AI service takes.</summary>
internal static class ChatInstructionExtensions
{
    /// <summary>The wire body of a turn, with the owner normalised.</summary>
    /// <param name="request">The turn.</param>
    /// <returns>The body.</returns>
    public static ChatBody ToBody(this ChatInstruction request) => new(
        OwnerRef.Normalize(request.OwnerRef),
        request.SiteId,
        request.ConversationId,
        request.Message,
        request.Locale);
}
