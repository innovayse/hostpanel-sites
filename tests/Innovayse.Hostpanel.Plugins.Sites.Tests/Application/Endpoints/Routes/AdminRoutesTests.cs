using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>The dashboard card, the admin overview and the admin service panel.</summary>
public sealed class AdminRoutesTests
{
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
            .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":55.5,\"held\":0,\"available\":55.5,\"paused\":false}")
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK,
                "{\"items\":[{\"number\":3,\"message\":\"m\",\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}],\"pageNumber\":1,\"pageSize\":5,\"totalCount\":1}");
        return world;
    }

    /// <summary>The client's dashboard card shows their available credits and how many of their services have a site.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_dashboard_card_shows_the_clients_credits_and_sites()
    {
        var world = World();
        world.Host.With(20, 7);

        var card = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.DashboardCredits, null, null), CancellationToken.None));

        card.GetProperty("available").GetDecimal().Should().Be(55);
        card.GetProperty("sites").GetInt32().Should().Be(1);
    }

    /// <summary>The admin overview shows short tile values and a product table, and never an address, a commit, a key or an id-only line.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_status_version_and_products_and_never_an_address_or_a_key()
    {
        var world = World();
        world.Settings["integration:innovayse-sites:startCredits"] = "6:120";

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("status").GetString().Should().Be("Connected");
        overview.GetProperty("connected").GetBoolean().Should().BeTrue();
        overview.GetProperty("problem").GetString().Should().BeEmpty();
        overview.GetProperty("version").GetString().Should().NotBeNullOrEmpty().And.NotContain("+");
        overview.TryGetProperty("hostingProducts", out _).Should().BeFalse();
        overview.GetProperty("creditsPacks").GetInt32().Should().Be(1);
        var rows = overview.GetProperty("products").EnumerateArray()
            .Select(row => (row.GetProperty("product").GetString(), row.GetProperty("purpose").GetString(), row.GetProperty("startCredits").GetString()))
            .ToList();
        rows.Should().Equal(("#6", "AI credits pack", "120 credits"));
        overview.GetRawText().Should().NotContain("example.test").And.NotContain(PluginSettingsTests.SitesKey).And.NotContain(PluginSettingsTests.AiKey);
    }

    /// <summary>The overview warns when credits products are sold but no order page address is set (#72), and only then.</summary>
    /// <param name="orderUrl">The order page address setting.</param>
    /// <param name="productIds">The credits product ids setting.</param>
    /// <param name="missing">Whether the warning is expected.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, "6", true)]
    [InlineData("https://panel.example.test/store/ai-hosting", "6", false)]
    [InlineData(null, "", false)]
    public async Task The_overview_warns_when_the_order_page_address_is_missing(string? orderUrl, string productIds, bool missing)
    {
        var world = World();
        world.Settings["integration:innovayse-sites:orderUrl"] = orderUrl;
        world.Settings["integration:innovayse-sites:creditsProductIds"] = productIds;

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("orderUrlMissing").GetBoolean().Should().Be(missing);
    }

    /// <summary>The overview names each product by what the host's catalog calls it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_names_products_by_the_host_catalog()
    {
        var world = World();
        var catalog = new CatalogHostApi { Products = { [6] = "AI credits 100" } };
        world.AdminHostOverride = catalog;

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("AI credits 100");
    }

    /// <summary>A host without the catalog gives no names, so every product is shown as <c>#id</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_ids_when_the_host_has_no_catalog()
    {
        var world = World();
        world.AdminHostOverride = new PlainHostApi(new FakeHostApi());

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("#6");
    }

    /// <summary>A product the catalog does not return, or returns with a blank name, is shown as <c>#id</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_the_id_of_a_product_the_catalog_does_not_name()
    {
        var world = World();
        world.AdminHostOverride = new CatalogHostApi { Products = { [6] = " " } };

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("#6");
    }

    /// <summary>More than 50 products are asked for in batches of at most 50 distinct ids, each product once.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_asks_the_catalog_in_batches_of_at_most_fifty_ids()
    {
        var world = World();
        var ids = Enumerable.Range(100, 120).ToList();
        world.Settings["integration:innovayse-sites:creditsProductIds"] = string.Join(',', ids);
        var catalog = new CatalogHostApi();
        ids.ForEach(id => catalog.Products[id] = $"Plan {id}");
        world.AdminHostOverride = catalog;

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        catalog.Batches.Select(batch => batch.Length).Should().Equal(50, 50, 20);
        catalog.Batches.SelectMany(batch => batch).Should().BeEquivalentTo(ids);
        ProductColumn(overview).Should().Equal(ids.Select(id => $"Plan {id}"));
    }

    /// <summary>The product column of the overview, in row order.</summary>
    /// <param name="overview">The overview's JSON.</param>
    /// <returns>What each row shows for its product.</returns>
    private static List<string?> ProductColumn(JsonElement overview) =>
        [.. overview.GetProperty("products").EnumerateArray().Select(row => row.GetProperty("product").GetString())];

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
