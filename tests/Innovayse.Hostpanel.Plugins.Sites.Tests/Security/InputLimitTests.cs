using System.Net;
using Innovayse.Hostpanel.Plugins.Sites.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fakes;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Security;

/// <summary>Bodies over 64 KB, and route values that are not positive integers, never reach an upstream.</summary>
public sealed class InputLimitTests
{
    /// <summary>The routes that take a body.</summary>
    public static TheoryData<HostRoute> BodyRoutes => new() { Routes.SiteCreate, Routes.ChatSend };

    /// <summary>A body over 64 KB is refused.</summary>
    /// <param name="route">The host route being called.</param>
    [Theory]
    [MemberData(nameof(BodyRoutes))]
    public async Task A_body_over_64_KB_is_refused(HostRoute route)
    {
        var world = new Calls();

        var reply = await world.ClientAsync(route, $"{{\"message\":\"{new string('a', 70_000)}\",\"name\":\"x\",\"slug\":\"abc\"}}");

        Calls.Problem(reply, HttpStatusCode.BadRequest);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A body not sent as JSON is refused.</summary>
    /// <param name="route">The host route being called.</param>
    [Theory]
    [MemberData(nameof(BodyRoutes))]
    public async Task A_body_not_sent_as_json_is_refused(HostRoute route)
    {
        var world = new Calls();
        var call = world.Call(route, new { message = "Hi", name = "Bakery", slug = "bakery" }, "10", contentType: "text/plain");

        Calls.Problem(await world.Plugin().HandleAsync(call, CancellationToken.None), HttpStatusCode.BadRequest);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A service id that is not a plain positive integer is not found.</summary>
    /// <param name="serviceId">The service id the route is called with.</param>
    [Theory]
    [InlineData("10.0")]
    [InlineData("1e1")]
    [InlineData(" 10")]
    [InlineData("+10")]
    [InlineData("0x0A")]
    public async Task A_service_id_that_is_not_a_plain_positive_integer_is_not_found(string serviceId)
    {
        var world = new Calls();

        Calls.Problem(await world.ClientAsync(Routes.SiteGet, serviceId: serviceId), HttpStatusCode.NotFound);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A caller without a client reference is not found.</summary>
    [Fact]
    public async Task A_caller_without_a_client_reference_is_not_found()
    {
        var world = new Calls { ClientRef = string.Empty };

        Calls.Problem(await world.ClientAsync(Routes.SiteGet), HttpStatusCode.NotFound);
    }
}
