using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>What <see cref="HostingChecks.ReadAsync"/> found: the plan the creation goes by, or the reply that ends the call.</summary>
/// <param name="Plan">The plan, or null when <paramref name="Problem"/> ends the call.</param>
/// <param name="Problem">The reply that ends the call, or null when <paramref name="Plan"/> is set.</param>
internal sealed record HostingRead(HostingPlan? Plan, PluginReply? Problem)
{
    /// <summary>The hosting can take the site.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The read.</returns>
    public static HostingRead Offered(HostingPlan plan) => new(plan, null);

    /// <summary>The hosting cannot take the site; the call ends with a sentence.</summary>
    /// <param name="problem">The reply.</param>
    /// <returns>The read.</returns>
    public static HostingRead Refused(PluginReply problem) => new(null, problem);
}
