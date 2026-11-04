using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The site behind a service as a route finds it: the site, a reply that ends the call, or neither (no site yet).</summary>
/// <param name="Site">The caller's site, or null when the service has none or a <paramref name="Problem"/> ends the call.</param>
/// <param name="Problem">The reply that ends the call (the site is gone or not the caller's), or null.</param>
internal sealed record SiteLookup(SiteInfo? Site, PluginReply? Problem)
{
    /// <summary>The service has no ready site: not an error, the route answers its own empty state.</summary>
    public static SiteLookup None { get; } = new(null, null);

    /// <summary>The caller's site.</summary>
    /// <param name="site">The site.</param>
    /// <returns>The lookup.</returns>
    public static SiteLookup Found(SiteInfo site) => new(site, null);

    /// <summary>A reply that ends the call.</summary>
    /// <param name="problem">The reply.</param>
    /// <returns>The lookup.</returns>
    public static SiteLookup Refused(PluginReply problem) => new(null, problem);
}
