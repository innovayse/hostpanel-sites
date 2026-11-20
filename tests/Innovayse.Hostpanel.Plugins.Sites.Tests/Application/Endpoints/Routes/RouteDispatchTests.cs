using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>
/// Dispatch by area, method and the declared template, as the host matches a call, and the problem codes the plugin
/// answers with.
/// </summary>
public sealed class RouteDispatchTests
{
    /// <summary>Calls whose area, method or template the plugin does not declare.</summary>
    public static TheoryData<HostRoute> Undeclared => new()
    {
        new HostRoute(PluginArea.Admin, PluginRouteMethod.Get, RouteTemplates.Site),
        new HostRoute(PluginArea.Client, PluginRouteMethod.Get, RouteTemplates.AdminOverview),
        new HostRoute(PluginArea.Client, PluginRouteMethod.Delete, RouteTemplates.Site),
        new HostRoute(PluginArea.Client, PluginRouteMethod.Get, "/services/{serviceId}/site/unknown"),
    };

    /// <summary>A call outside the declared area method and template is not found.</summary>
    /// <param name="route">The host route being called.</param>
    [Theory]
    [MemberData(nameof(Undeclared))]
    public async Task A_call_outside_the_declared_area_method_and_template_is_not_found(HostRoute route)
    {
        var world = new Calls();

        var reply = await world.ClientAsync(route);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        reply.Code.Should().Be("site_not_found");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A problem code is the sentence key in snake case.</summary>
    /// <param name="key">The sentence key a route refuses with.</param>
    /// <param name="code">The problem code expected for the key.</param>
    [Theory]
    [InlineData("site.notFound", "site_not_found")]
    [InlineData("create.noHosting", "create_no_hosting")]
    [InlineData("create.hostLimitReached", "create_host_limit_reached")]
    [InlineData("plugin.notConfigured", "plugin_not_configured")]
    [InlineData("chat.badMessage", "chat_bad_message")]
    public void A_problem_code_is_the_sentence_key_in_snake_case(string key, string code)
    {
        RouteContext.ProblemCode(key).Should().Be(code);
    }

    /// <summary>A problem carries the code and the sentence in the callers language.</summary>
    [Fact]
    public async Task A_problem_carries_the_code_and_the_sentence_in_the_callers_language()
    {
        var reply = await new Calls().ClientAsync(HostRoutes.ChatSend, new { message = string.Empty }, language: "ru");

        Calls.Problem(reply, HttpStatusCode.BadRequest).Should().Be("Напишите сообщение длиной до 8000 символов.");
        reply.Code.Should().Be("chat_bad_message");
    }
}
