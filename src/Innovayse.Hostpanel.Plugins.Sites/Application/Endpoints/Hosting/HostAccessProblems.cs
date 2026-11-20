using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>
/// The one place a refusal of the host's hosting access (an SSH key, a website, a database, the capability check) becomes a
/// sentence and a status, so every step of the creation answers a reason the same way.
/// </summary>
internal static class HostAccessProblems
{
    /// <summary>
    /// The reply for a refusal: one sentence per reason the host gives, so the client knows whether to wait, retry or ask
    /// support. A reason the host may add later still answers a sentence, never a fault.
    /// </summary>
    /// <param name="route">The route context, for the language.</param>
    /// <param name="failure">Why the host refused.</param>
    /// <returns>The problem reply.</returns>
    public static PluginReply Reply(RouteContext route, PluginHostAccessFailure failure) => failure switch
    {
        PluginHostAccessFailure.NotAllowed => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateHostNotAllowed),
        PluginHostAccessFailure.NotFound => route.Problem(HttpStatusCode.NotFound, TextKeys.CreateHostNotFound),
        PluginHostAccessFailure.Unavailable => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateHostUnavailable),
        PluginHostAccessFailure.LimitReached => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateHostLimitReached),
        PluginHostAccessFailure.ServerUnavailable => route.Problem(HttpStatusCode.ServiceUnavailable, TextKeys.CreateHostServerUnavailable),
        PluginHostAccessFailure.InvalidRequest => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateHostInvalid),
        PluginHostAccessFailure.Conflict => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateHostConflict),
        _ => route.Problem(HttpStatusCode.Conflict, TextKeys.CreateNoHosting),
    };
}
