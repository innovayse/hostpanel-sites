using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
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
        world.Settings["integration:innovayse-sites:startCredits"] = "4:120";

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("status").GetString().Should().Be("Connected");
        overview.GetProperty("connected").GetBoolean().Should().BeTrue();
        overview.GetProperty("problem").GetString().Should().BeEmpty();
        overview.GetProperty("version").GetString().Should().NotBeNullOrEmpty().And.NotContain("+");
        overview.GetProperty("hostingProducts").GetInt32().Should().Be(2);
        overview.GetProperty("creditsPacks").GetInt32().Should().Be(1);
        var rows = overview.GetProperty("products").EnumerateArray()
            .Select(row => (row.GetProperty("product").GetString(), row.GetProperty("purpose").GetString(), row.GetProperty("startCredits").GetString()))
            .ToList();
        rows.Should().Equal(("#4", "Website hosting", "120 credits"), ("#7", "Website hosting", "None"), ("#6", "AI credits pack", "None"));
        overview.GetRawText().Should().NotContain("example.test").And.NotContain(PluginSettingsTests.SitesKey).And.NotContain(PluginSettingsTests.AiKey);
    }

    /// <summary>The overview names each product by what the host's catalog calls it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_names_products_by_the_host_catalog()
    {
        var world = World();
        var catalog = new CatalogHostApi { Products = { [4] = "Business Hosting", [6] = "AI credits 100" } };
        world.AdminHostOverride = catalog;

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("Business Hosting", "#7", "AI credits 100");
    }

    /// <summary>A host without the catalog gives no names, so every product is shown as <c>#id</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_ids_when_the_host_has_no_catalog()
    {
        var world = World();
        world.AdminHostOverride = new PlainHostApi(new FakeHostApi());

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("#4", "#7", "#6");
    }

    /// <summary>A product the catalog does not return, or returns with a blank name, is shown as <c>#id</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_the_id_of_a_product_the_catalog_does_not_name()
    {
        var world = World();
        world.AdminHostOverride = new CatalogHostApi { Products = { [4] = "Business Hosting", [7] = " " } };

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        ProductColumn(overview).Should().Equal("Business Hosting", "#7", "#6");
    }

    /// <summary>More than 50 products are asked for in batches of at most 50 distinct ids, each product once.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_asks_the_catalog_in_batches_of_at_most_fifty_ids()
    {
        var world = World();
        var ids = Enumerable.Range(100, 120).ToList();
        world.Settings["integration:innovayse-sites:prodProductIds"] = string.Join(',', ids);
        var catalog = new CatalogHostApi();
        ids.ForEach(id => catalog.Products[id] = $"Plan {id}");
        world.AdminHostOverride = catalog;

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        catalog.Batches.Select(batch => batch.Length).Should().Equal(50, 50, 21);
        catalog.Batches.SelectMany(batch => batch).Should().BeEquivalentTo([.. ids, 6]);
        ProductColumn(overview).Take(120).Should().Equal(ids.Select(id => $"Plan {id}"));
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

    /// <summary>
    /// Today's host binds no client to an admin call, so the service panel says so in the caller's language instead of
    /// answering "not found", and shows no site even though the client's own store records one.
    /// </summary>
    /// <param name="language">The admin's language.</param>
    /// <param name="notice">A fragment of the notice in that language.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("en", "does not tell the plugin whose service")]
    [InlineData("ru", "не сообщает плагину")]
    [InlineData("hy", "չի հայտնում պլագինին")]
    public async Task The_admin_service_panel_without_a_client_bound_by_the_host_answers_unbound_with_a_notice(string language, string notice)
    {
        var world = World();

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10", language), CancellationToken.None);

        var panel = Calls.Json(reply);
        panel.GetProperty("status").GetString().Should().Be(SiteStatuses.Unbound);
        panel.GetProperty("notice").GetString().Should().Contain(notice);
        panel.GetProperty("versions").EnumerateArray().Should().BeEmpty();
        panel.TryGetProperty("domain", out _).Should().BeFalse();
    }

    /// <summary>The unbound panel reads nothing: no upstream call and no store read can leak another client's site into it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_unbound_admin_service_panel_calls_no_upstream_and_writes_no_store()
    {
        var world = World();
        var before = world.AdminStore.Dump();

        await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminService, null, "10"), CancellationToken.None);

        world.Http.Requests.Should().BeEmpty();
        world.AdminStore.Dump().Should().Be(before);
    }
}
