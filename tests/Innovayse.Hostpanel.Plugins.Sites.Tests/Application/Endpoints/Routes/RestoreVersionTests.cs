using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>The restore of an earlier version onto the preview, and how a service's binding is read from the host.</summary>
public sealed class RestoreVersionTests
{
    /// <summary>A client world whose live service has a site, which the site service answers.</summary>
    /// <returns>The world.</returns>
    private static Calls WithSite()
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/versions/", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"status\":\"Running\"}");
        return world;
    }

    /// <summary>Any version is put on the preview through the site service's preview deployment, and only there.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Restore_puts_the_named_version_on_the_preview()
    {
        var world = WithSite();

        var reply = Calls.Json(await world.ClientAsync(HostRoutes.SiteVersionRestore, new { number = 2 }));

        reply.GetProperty("message").GetString().Should().Contain("2");
        world.Http.Requests.Last().Method.Should().Be(HttpMethod.Post);
        world.Http.Requests.Last().PathAndQuery.Should().Be($"/api/v1/sites/{Calls.SiteId}/versions/2/deploy-stage");
        world.Http.Requests.Should().NotContain(request => request.PathAndQuery.EndsWith("/publish", StringComparison.Ordinal));
    }

    /// <summary>A call that names no whole version number from 1 up reaches no deployment.</summary>
    /// <param name="body">The body as JSON.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"number":0}""")]
    [InlineData("""{"number":"x"}""")]
    public async Task Restore_naming_no_version_is_refused(string body)
    {
        var world = WithSite();

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteVersionRestore, JsonDocument.Parse(body).RootElement), HttpStatusCode.BadRequest);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>The service's refusals each have their own sentence.</summary>
    /// <param name="status">The upstream's status.</param>
    /// <param name="code">The upstream's code.</param>
    /// <param name="expected">The status the client gets.</param>
    /// <param name="fragment">A fragment of the sentence.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "VERSION_NOT_FOUND", HttpStatusCode.NotFound, "no such version")]
    [InlineData(HttpStatusCode.Conflict, "DEPLOYMENT_IN_PROGRESS_CONFLICT", HttpStatusCode.Conflict, "already running")]
    [InlineData(HttpStatusCode.Conflict, "SOMETHING_ELSE_CONFLICT", HttpStatusCode.Conflict, "built")]
    public async Task Restore_refusals_are_answered_in_a_sentence(HttpStatusCode status, string code, HttpStatusCode expected, string fragment)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/versions/", status, $"{{\"type\":\"{code}\"}}");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteVersionRestore, new { number = 2 }), expected).Should().Contain(fragment);
    }

    /// <summary>A service the host does not bind to the plugin and that holds no site is read as one with no AI site; a bound one is not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_service_is_one_to_build_on_when_the_host_grants_hosting_access_for_it()
    {
        var world = new Calls();

        var bound = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet, serviceId: "10"));
        var unbound = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet, serviceId: "12"));

        bound.GetProperty("status").GetString().Should().Be("none");
        unbound.GetProperty("status").GetString().Should().Be("elsewhere");
    }

    /// <summary>A host that refuses the access for another reason than the binding still counts the service as one to build on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_service_the_host_cannot_serve_just_now_is_still_bound()
    {
        var world = new Calls();
        world.Host.CapabilitiesFailure = PluginHostAccessFailure.ServerUnavailable;

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet, serviceId: "10"));

        site.GetProperty("status").GetString().Should().Be("none");
    }
}
