using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>The dashboard card, the admin overview and the admin service panel.</summary>
public sealed class AdminRoutesTests
{
    /// <summary>The site service's launch allow-list.</summary>
    private const string AllowedOwners = "/api/v1/access/allowed-owners";

    /// <summary>A world whose client has the site on service 10, with the site service and the AI service answering for it.</summary>
    /// <param name="withSite">Whether the client's store already records the site of service 10.</param>
    /// <returns>The world.</returns>
    private static Calls World(bool withSite = true)
    {
        var world = new Calls();
        if (withSite)
        {
            world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        }

        world.Http
            .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
            .On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.Unauthorized, "{\"type\":\"AI_KEY_MISSING\"}")
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK,
                "{\"items\":[{\"number\":3,\"message\":\"m\",\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}],\"pageNumber\":1,\"pageSize\":5,\"totalCount\":1}");
        return world;
    }

    /// <summary>The client's dashboard card says whether their AI account is connected and how many of their services have a site.</summary>
    /// <param name="connected">Whether the client connected a key.</param>
    /// <param name="expected">What the card says about the account.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true, "Connected")]
    [InlineData(false, "Not connected")]
    public async Task The_dashboard_card_shows_the_clients_ai_account_and_sites(bool connected, string expected)
    {
        var world = World();
        world.Host.With(20, 7);
        if (connected)
        {
            // 404 is how the AI service answers a key it takes, asked for a conversation that does not exist.
            world.Connect().Http.On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.NotFound, "{}");
        }

        var card = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.Dashboard, null, null), CancellationToken.None));

        card.GetProperty("aiAccount").GetString().Should().Be(expected);
        card.GetProperty("sites").GetInt32().Should().Be(1);
    }

    /// <summary>The dashboard card asks for a new key when the AI service refuses the stored one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_dashboard_card_asks_for_a_new_key_when_the_stored_one_is_refused()
    {
        var world = World().Connect();
        world.Http.On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.Unauthorized, "{\"type\":\"AI_KEY_REVOKED\"}");

        var card = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.Dashboard, null, null), CancellationToken.None));

        card.GetProperty("aiAccount").GetString().Should().Be("Needs a new key");
    }

    /// <summary>The admin overview shows short tile values, and never an address, a commit or a key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_status_and_version_and_never_an_address_or_a_key()
    {
        var world = World();

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("status").GetString().Should().Be("Connected");
        overview.GetProperty("connected").GetBoolean().Should().BeTrue();
        overview.GetProperty("problem").GetString().Should().BeEmpty();
        overview.GetProperty("version").GetString().Should().NotBeNullOrEmpty().And.NotContain("+");
        overview.GetRawText().Should().NotContain("example.test").And.NotContain(PluginSettingsTests.SitesKey);
    }

    /// <summary>A refused key shows "Not connected" and the sentence saying what to fix, not a connected status.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_of_a_refused_key_says_not_connected_and_what_to_fix()
    {
        var world = new Calls();
        world.Http.On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.Unauthorized, "{}");

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("status").GetString().Should().Be("Not connected");
        overview.GetProperty("connected").GetBoolean().Should().BeFalse();
        overview.GetProperty("problem").GetString().Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>The build metadata after <c>+</c> (the commit) is cut from the shown version.</summary>
    /// <param name="informational">The assembly's informational version.</param>
    /// <param name="expected">What the overview shows.</param>
    [Theory]
    [InlineData("2.4.0+c77bcf5ea0781174dbdb1a3f564ca93e07cfe1d8", "2.4.0")]
    [InlineData("2.4.0-rc.1+abc", "2.4.0-rc.1")]
    [InlineData("2.4.0", "2.4.0")]
    [InlineData(null, "unknown")]
    [InlineData("+abc", "unknown")]
    public void The_shown_version_has_no_build_metadata(string? informational, string expected)
    {
        AdminRoutes.SemanticVersion(informational, "unknown").Should().Be(expected);
    }

    /// <summary>The admin service panel reads the site of the service's own client, whom the host binds to the call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_service_panel_shows_the_site_of_the_services_client()
    {
        var world = World();

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None));

        panel.GetProperty("status").GetString().Should().Be("Active");
        panel.GetProperty("domain").GetString().Should().Be("bakery.example.test");
        panel.GetProperty("versions").EnumerateArray().Should().HaveCount(1);
    }

    /// <summary>The admin service panel of a service the site service refused to launch says so, and one without a refusal does not (#80).</summary>
    /// <param name="refused">Whether a launch refusal is recorded for service 10.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_admin_service_panel_shows_a_launch_refusal(bool refused)
    {
        var world = World(withSite: false);
        world.Http.On(HttpMethod.Get, AllowedOwners, HttpStatusCode.OK, "[]");
        if (refused)
        {
            world.Store.Values["launch:10"] = JsonSerializer.Serialize(new { at = DateTimeOffset.UnixEpoch });
        }

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None));

        panel.GetProperty("status").GetString().Should().Be("none");
        panel.GetProperty("launchRefused").GetBoolean().Should().Be(refused);
    }

    /// <summary>The panel says whether the builder is open for the service's client and offers the one action that changes it, never naming the owner.</summary>
    /// <param name="admitted">Whether the client is on the launch allow-list.</param>
    /// <param name="access">What the panel says.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true, "Open")]
    [InlineData(false, "Not open")]
    public async Task The_admin_service_panel_shows_whether_the_builder_is_open_for_the_client(bool admitted, string access)
    {
        var world = World(withSite: false);
        world.Store.Values["launch:10"] = JsonSerializer.Serialize(new { at = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, AllowedOwners, HttpStatusCode.OK, JsonSerializer.Serialize(new[] { new { ownerRef = admitted ? world.Owner : "hp1:another" } }));

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None));

        panel.GetProperty("access").GetString().Should().Be(access);
        panel.GetProperty("canAllow").GetBoolean().Should().Be(!admitted);
        panel.GetProperty("canRemove").GetBoolean().Should().Be(admitted);
        panel.GetProperty("launchRefused").GetBoolean().Should().Be(!admitted);
        panel.GetRawText().Should().NotContain(world.Owner);
    }

    /// <summary>An allow-list that cannot be read leaves the rest of the panel and offers neither action.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_service_panel_stays_when_the_allow_list_cannot_be_read()
    {
        var world = World(withSite: false);
        world.Store.Values["launch:10"] = JsonSerializer.Serialize(new { at = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, AllowedOwners, HttpStatusCode.ServiceUnavailable, "{}");

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None));

        panel.GetProperty("status").GetString().Should().Be("none");
        panel.GetProperty("access").GetString().Should().Be("Unknown");
        panel.GetProperty("launchRefused").GetBoolean().Should().BeFalse("the warning names a button that is not offered now");
        panel.GetProperty("canAllow").GetBoolean().Should().BeFalse();
        panel.GetProperty("canRemove").GetBoolean().Should().BeFalse();
    }

    /// <summary>Opening the builder admits the service's own client, forgets the refusal, and answers the same for one already admitted.</summary>
    /// <param name="status">What the site service answers.</param>
    /// <param name="body">Its body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created, "{}")]
    [InlineData(HttpStatusCode.Conflict, "{\"type\":\"ALLOWED_OWNER_EXISTS\"}")]
    public async Task Opening_the_builder_admits_the_services_client(HttpStatusCode status, string body)
    {
        var world = World(withSite: false);
        world.Store.Values["launch:10"] = JsonSerializer.Serialize(new { at = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Post, AllowedOwners, status, body);

        var reply = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminServiceAccessAllow, null, "10"), CancellationToken.None));

        reply.GetProperty("message").GetString().Should().Contain("is open");
        JsonDocument.Parse(world.Http.Requests.Single().Body).RootElement.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
        world.Store.Values.Should().NotContainKey("launch:10");
    }

    /// <summary>Closing the builder takes the service's own client off the list, and answers the same for one not on it.</summary>
    /// <param name="status">What the site service answers.</param>
    /// <param name="body">Its body, or null.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NoContent, null)]
    [InlineData(HttpStatusCode.NotFound, "{\"type\":\"ALLOWED_OWNER_NOT_FOUND\"}")]
    public async Task Closing_the_builder_removes_the_services_client(HttpStatusCode status, string? body)
    {
        var world = World();
        world.Http.On(HttpMethod.Delete, AllowedOwners, status, body);

        var reply = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminServiceAccessRemove, null, "10"), CancellationToken.None));

        reply.GetProperty("message").GetString().Should().Contain("closed");
        Uri.UnescapeDataString(world.Http.Requests.Single().Url.AbsolutePath).Should().Be($"{AllowedOwners}/{world.Owner}");
    }

    /// <summary>Opening or closing the builder without a client the host bound, or refused by the site service, changes nothing and says so.</summary>
    /// <param name="allow">Whether the call opens the builder.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Builder_access_never_changes_without_a_bound_client_and_never_hides_a_failure(bool allow)
    {
        var route = allow ? HostRoutes.AdminServiceAccessAllow : HostRoutes.AdminServiceAccessRemove;
        var unbound = World();
        unbound.AdminBindsClient = false;
        var refused = World();
        refused.Http.On(allow ? HttpMethod.Post : HttpMethod.Delete, AllowedOwners, HttpStatusCode.Forbidden, "{}");

        Calls.Problem(await unbound.Plugin().HandleAsync(unbound.Call(route, null, "10"), CancellationToken.None), HttpStatusCode.NotFound);
        Calls.Problem(await refused.Plugin().HandleAsync(refused.Call(route, null, "10"), CancellationToken.None), HttpStatusCode.BadGateway);

        unbound.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A call the host bound to no client (a service it does not know) is not found, and reads nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_service_panel_without_a_client_is_not_found_and_reads_nothing()
    {
        var world = World();
        world.AdminBindsClient = false;

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A route naming another service than the one the host bound the call to is not found.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_service_panel_refuses_a_route_that_names_another_service_than_the_bound_one()
    {
        var world = World();
        var query = new Dictionary<string, IReadOnlyList<string>> { ["serviceId"] = ["11"] };

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10", query: query), CancellationToken.None);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>The rollback names the version live now as the one to undo, and asks for no database restore.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_rollback_undoes_the_live_version_and_only_that_one()
    {
        var world = World();
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson().Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r3\""))
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.OK,
                "{\"number\":3,\"message\":\"m\",\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}")
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/prod/rollback", HttpStatusCode.Created, "{\"id\":\"" + Guid.NewGuid() + "\",\"status\":\"Running\"}");

        var reply = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminServiceRollback, null, "10"), CancellationToken.None));

        reply.GetProperty("message").GetString().Should().Contain("going back");
        var sent = world.Http.Requests.Single(request => request.Url.AbsolutePath.EndsWith("/prod/rollback", StringComparison.Ordinal));
        sent.Body.Should().Contain("\"expectedVersion\":3").And.NotContain("withDatabase");
    }

    /// <summary>A site with nothing live has nothing to roll back to, and nothing is sent upstream.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_rollback_of_a_site_with_nothing_live_is_refused()
    {
        var world = World();

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminServiceRollback, null, "10"), CancellationToken.None);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("no earlier live version");
        world.Http.Requests.Should().NotContain(request => request.Url.AbsolutePath.EndsWith("/prod/rollback", StringComparison.Ordinal));
    }
}
