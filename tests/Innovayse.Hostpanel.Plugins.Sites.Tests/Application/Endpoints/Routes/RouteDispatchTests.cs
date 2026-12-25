using System.Net;
using System.Text.Json;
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

    /// <summary>
    /// On a service of the client that holds no AI site (the hosting account a site deploys to), the AI site tab's status
    /// read answers a note and its credits read the client's credits, never the "no such site" problem (#39).
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_site_tab_on_a_service_without_an_ai_site_reads_a_note_and_the_credits()
    {
        var world = new Calls();
        world.Http.On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":55.5,\"held\":0,\"available\":55.5,\"paused\":false}");

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet, serviceId: "12"));
        var credits = Calls.Json(await world.ClientAsync(HostRoutes.SiteCredits, serviceId: "12"));

        site.GetProperty("hasSite").GetBoolean().Should().BeFalse();
        site.GetProperty("status").GetString().Should().Be(SiteStatuses.Elsewhere);
        site.GetProperty("statusText").GetString().Should().Be("This service has no AI site. Open the AI site tab of the service your site is built on.");
        credits.GetProperty("available").GetDecimal().Should().Be(55m);
    }

    /// <summary>
    /// On a service without an AI site the builder's top line reads as no site, with no builder to open and no credits,
    /// never the "no such site" problem its badges would print (#71).
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_builder_state_on_a_service_without_an_ai_site_reads_as_no_site()
    {
        var world = new Calls();

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState, serviceId: "12"));

        state.GetProperty("liveText").GetString().Should().Be("No site yet");
        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
        state.GetProperty("canPreview").GetBoolean().Should().BeFalse();
        state.GetProperty("builderPath").ValueKind.Should().Be(JsonValueKind.Null);
        state.GetProperty("creditsText").ValueKind.Should().Be(JsonValueKind.Null);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A create on a service whose product the host does not bind gets the host's own reason, not a bare not found.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_create_on_an_unbound_service_answers_the_hosts_reason()
    {
        var world = new Calls();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, new { slug = "bakery", name = "Bakery" }, serviceId: "12");

        Calls.Problem(reply, HttpStatusCode.Conflict);
        reply.Code.Should().NotBe("site_not_found");
    }

    /// <summary>Every other call on a service without an AI site, and any call on a service that is not the caller's, stays not found.</summary>
    /// <param name="route">The host route being called.</param>
    /// <param name="serviceId">The service the call names.</param>
    [Theory]
    [MemberData(nameof(OutsideRefused))]
    public async Task Other_calls_on_a_service_without_an_ai_site_stay_not_found(HostRoute route, string serviceId)
    {
        var world = new Calls();

        var reply = await world.ClientAsync(route, serviceId: serviceId);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        reply.Code.Should().Be("site_not_found");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>Calls that keep the not found answer: writes and other reads on a service without a site, and an unknown service.</summary>
    public static TheoryData<HostRoute, string> OutsideRefused => new()
    {
        { HostRoutes.SiteVersions, "12" },
        { HostRoutes.SiteGet, "999" },
        { HostRoutes.SiteState, "999" },
        { HostRoutes.SiteCredits, "999" },
    };
}
