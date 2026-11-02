using System.Net;
using System.Text.Json;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Endpoints;

/// <summary>The dashboard card, the admin overview and the admin service panel.</summary>
public sealed class AdminRoutesTests
{
    private static Calls World(bool withSite = true)
    {
        var world = new Calls();
        if (withSite)
        {
            world.Store.Values["site:10"] = JsonSerializer.SerializeToElement(new { siteId = Calls.SiteId, stageServiceId = 13, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        }

        world.Http
            .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
            .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":55.5,\"held\":0,\"available\":55.5,\"paused\":false}")
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK,
                "{\"items\":[{\"number\":3,\"message\":\"m\",\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}],\"pageNumber\":1,\"pageSize\":5,\"totalCount\":1}");
        return world;
    }

    [Fact]
    public async Task The_dashboard_card_shows_the_clients_credits_and_sites()
    {
        var world = World();
        world.Host.With(20, 7);

        var card = Calls.Json(await world.Plugin().HandleAsync(world.Call(RouteIds.DashboardCredits, PluginArea.Client, null, null), CancellationToken.None));

        card.GetProperty("available").GetDecimal().Should().Be(55);
        card.GetProperty("sites").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task The_admin_overview_shows_connection_products_and_version_and_never_a_key()
    {
        var world = World();

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(RouteIds.AdminOverview, PluginArea.Admin, null, null), CancellationToken.None));

        overview.GetProperty("connection").GetString().Should().Contain("Connected");
        overview.GetProperty("products").GetString().Should().Contain("4").And.Contain("5").And.Contain("isites.credits");
        overview.GetProperty("keys").GetString().Should().NotBeNullOrEmpty();
        overview.GetProperty("version").GetString().Should().NotBeNullOrEmpty();
        overview.GetRawText().Should().NotContain(PluginSettingsTests.SitesKey).And.NotContain(PluginSettingsTests.AiKey);
    }

    [Fact]
    public async Task The_admin_service_panel_shows_the_site_of_the_verified_service_from_that_clients_store()
    {
        var world = World();

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(RouteIds.AdminService, PluginArea.Admin, null, "10"), CancellationToken.None));

        panel.GetProperty("status").GetString().Should().Be("Active");
        panel.GetProperty("domain").GetString().Should().Be("bakery.example.test");
        panel.GetProperty("versions").EnumerateArray().Single().GetProperty("number").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task The_admin_service_panel_without_a_site_says_none()
    {
        var world = World(withSite: false);

        var panel = Calls.Json(await world.Plugin().HandleAsync(world.Call(RouteIds.AdminService, PluginArea.Admin, null, "10"), CancellationToken.None));

        panel.GetProperty("status").GetString().Should().Be("none");
    }
}
