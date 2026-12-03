using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>What <see cref="RouteContext.ReadAsync"/> found: the verified context of a call, or the reply that ends it.</summary>
/// <param name="Context">The context, or null when <paramref name="Reply"/> ends the call.</param>
/// <param name="Reply">The reply that ends the call, or null when <paramref name="Context"/> is set.</param>
internal sealed record RouteRead(RouteContext? Context, PluginReply? Reply)
{
    /// <summary>
    /// Gets a value indicating whether the call ended only because its service is not one the host binds to the plugin and
    /// holds no site (a hosting service of the same client the AI site tab is also shown on); a read the tab makes then
    /// answers a neutral note instead.
    /// </summary>
    public bool OutsideSites { get; private init; }

    /// <summary>The call is verified.</summary>
    /// <param name="context">Its context.</param>
    /// <returns>The read.</returns>
    public static RouteRead Verified(RouteContext context) => new(context, null);

    /// <summary>The call ends with a reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The read.</returns>
    public static RouteRead Ended(PluginReply reply) => new(null, reply);

    /// <summary>The call names a valid service of the caller that holds no AI site, and ends with a reply.</summary>
    /// <param name="reply">The reply for any route that has no neutral answer.</param>
    /// <returns>The read.</returns>
    public static RouteRead Outside(PluginReply reply) => new(null, reply) { OutsideSites = true };
}
