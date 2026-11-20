using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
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

    /// <summary>The admin overview shows the connection, the products and the version, and never a key value.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_admin_overview_shows_connection_products_and_version_and_never_a_key()
    {
        var world = World();

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null), CancellationToken.None));

        overview.GetProperty("connection").GetString().Should().Contain("Connected");
        overview.GetProperty("products").GetString().Should().Contain("4").And.Contain("6").And.Contain("isites.credits");
        overview.GetProperty("keys").GetString().Should().NotBeNullOrEmpty();
        overview.GetProperty("version").GetString().Should().NotBeNullOrEmpty();
        overview.GetRawText().Should().NotContain(PluginSettingsTests.SitesKey).And.NotContain(PluginSettingsTests.AiKey);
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
