using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>What <see cref="RouteContext.ReadAsync"/> found: the verified context of a call, or the reply that ends it.</summary>
/// <param name="Context">The context, or null when <paramref name="Reply"/> ends the call.</param>
/// <param name="Reply">The reply that ends the call, or null when <paramref name="Context"/> is set.</param>
internal sealed record RouteRead(RouteContext? Context, PluginReply? Reply)
{
    /// <summary>The call is verified.</summary>
    /// <param name="context">Its context.</param>
    /// <returns>The read.</returns>
    public static RouteRead Verified(RouteContext context) => new(context, null);

    /// <summary>The call ends with a reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The read.</returns>
    public static RouteRead Ended(PluginReply reply) => new(null, reply);
}
