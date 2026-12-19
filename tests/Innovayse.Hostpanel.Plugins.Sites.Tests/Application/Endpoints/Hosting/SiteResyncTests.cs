using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Hosting;

/// <summary>
/// <c>site.resync</c>: after the hosting service's domain changed, the site is moved to it: websites under the new names, a new
/// deploy key bound with the new domains, and only then the old key revoked.
/// </summary>
public sealed class SiteResyncTests
{
    /// <summary>The domain the hosting service has after the change.</summary>
    private const string NewDomain = "fresh.example.test";

    /// <summary>A ready site on <c>bakery.example.test</c>, whose service now has <see cref="NewDomain"/>, with its old key live.</summary>
    /// <param name="oldKey">The key the site was bound with.</param>
    /// <returns>The world.</returns>
    private static Calls World(out Guid oldKey)
    {
        var world = new Calls();
        oldKey = Guid.NewGuid();
        world.Host.LiveKeys[oldKey] = Calls.Prod;
        world.Host.Services[0] = world.Host.Services[0] with { Domain = NewDomain };
        world.Store.Values["site:10"] = JsonSerializer.Serialize(
            new { siteId = Calls.SiteId, prodKeyId = oldKey, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.OK, world.SiteJson());
        return world;
    }

    /// <summary>The move makes both websites under the new names, binds a new key with the new domains, then revokes the old key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task The_move_binds_the_new_domains_with_a_new_key_and_revokes_the_old_one()
    {
        var world = World(out var oldKey);

        var reply = Calls.Json(await world.ClientAsync(HostRoutes.SiteResync));

        reply.GetProperty("message").GetString().Should().Contain(NewDomain);
        world.Host.Calls.Should().Equal(
            "capabilities:10", $"website:{NewDomain}", $"website:preview.{NewDomain}", "issue:10", "revoke:10");
        var put = world.Http.Requests.Single(request => request.Method == HttpMethod.Put);
        var target = JsonDocument.Parse(put.Body).RootElement;
        target.GetProperty("domain").GetString().Should().Be(NewDomain);
        target.GetProperty("previewDomain").GetString().Should().Be($"preview.{NewDomain}");
        world.Host.LiveKeys.Should().ContainSingle().Which.Key.Should().NotBe(oldKey);
        var stored = world.Store.Json("site:10");
        stored.GetProperty("prodKeyId").GetGuid().Should().Be(world.Host.LiveKeys.Single().Key);
        stored.GetProperty("state").GetString().Should().Be("Ready");
    }

    /// <summary>Inside a shared zone the stage gets the sibling name the zone covers.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Inside_a_shared_zone_the_stage_gets_the_sibling_name()
    {
        var world = World(out _);
        world.Host.Capabilities = world.Host.Capabilities with { SharedZones = ["example.test"] };

        await world.ClientAsync(HostRoutes.SiteResync);

        world.Host.Websites.Should().ContainKey("fresh-stage.example.test");
        var put = world.Http.Requests.Single(request => request.Method == HttpMethod.Put);
        JsonDocument.Parse(put.Body).RootElement.GetProperty("previewDomain").GetString().Should().Be("fresh-stage.example.test");
    }

    /// <summary>A site already on the service's domain is not touched: no key, no website, no binding.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_site_already_on_the_domain_is_not_touched()
    {
        var world = World(out var oldKey);
        world.Host.Services[0] = world.Host.Services[0] with { Domain = "bakery.example.test" };

        var reply = await world.ClientAsync(HostRoutes.SiteResync);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("already");
        world.Host.Calls.Should().Equal("capabilities:10");
        world.Host.LiveKeys.Keys.Should().Equal(oldKey);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Put);
    }

    /// <summary>A binding the site service refuses revokes the new key and keeps the old one, so the site still deploys.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_refused_binding_revokes_the_new_key_and_keeps_the_old_one()
    {
        var world = World(out var oldKey);
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.InternalServerError);

        var reply = await world.ClientAsync(HostRoutes.SiteResync);

        Calls.Problem(reply, HttpStatusCode.BadGateway);
        world.Host.LiveKeys.Keys.Should().Equal(oldKey);
        world.Store.Json("site:10").GetProperty("prodKeyId").GetGuid().Should().Be(oldKey);
    }

    /// <summary>A service without a site has nothing to move, and nothing is touched.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_service_without_a_site_has_nothing_to_move()
    {
        var world = World(out _);
        world.Store.Values.Remove("site:10");

        var reply = await world.ClientAsync(HostRoutes.SiteResync);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        world.Host.Calls.Should().BeEmpty();
    }

    /// <summary>A suspended hosting cannot move its site.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_suspended_hosting_cannot_move_its_site()
    {
        var world = World(out _);
        world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };

        var reply = await world.ClientAsync(HostRoutes.SiteResync);

        Calls.Problem(reply, HttpStatusCode.Conflict);
        world.Host.Calls.Should().BeEmpty();
    }
}
