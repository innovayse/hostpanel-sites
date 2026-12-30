using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Panel;

/// <summary>The owner's packs and settings, and the client's balance, packs and welcome gift.</summary>
public sealed class SellingAndCreditsTests
{
    /// <summary>A connected world whose admin calls reach a host that sells, the same catalogue the client sees.</summary>
    /// <returns>The world.</returns>
    private static Calls World()
    {
        var world = new Calls().Connect();
        world.AdminHostOverride = world.Host;
        world.Http.On(HttpMethod.Get, "/v1/key/panel/clients/", HttpStatusCode.OK, PanelJson.Client(world.Owner, 30m));
        world.Http.On(HttpMethod.Post, "/v1/key/panel/clients/", HttpStatusCode.OK, "{}");
        return world;
    }

    /// <summary>Saves a pack as the admin form does.</summary>
    /// <param name="world">The world.</param>
    /// <param name="body">The form.</param>
    /// <returns>The reply.</returns>
    private static Task<PluginReply> SaveAsync(Calls world, object body) =>
        world.Plugin().HandleAsync(world.Call(HostRoutes.PackSave, body, null), CancellationToken.None);

    /// <summary>A saved pack becomes an offer with its credits, and the client is offered it with its checkout.</summary>
    [Fact]
    public async Task A_saved_pack_is_offered_to_the_client()
    {
        var world = World();

        Calls.Json(await SaveAsync(world, new { key = "credits-500", name = "500 credits", credits = "500", price = 10 }));
        var view = Calls.Json(await world.ClientAsync(HostRoutes.Credits));

        world.Host.SavedOffers.Should().ContainSingle().Which.Metadata.Should().Be("{\"credits\":500}");
        view.GetProperty("balance").GetString().Should().Be("30");
        view.GetProperty("pack1").GetProperty("show").GetBoolean().Should().BeTrue();
        view.GetProperty("pack1").GetProperty("path").GetString().Should().Be("/checkout/credits-500");
        view.GetProperty("pack1").GetProperty("text").GetString().Should().Contain("500").And.Contain("10 USD");
        view.GetProperty("pack2").GetProperty("show").GetBoolean().Should().BeFalse();
    }

    /// <summary>A form that does not describe a pack saves nothing.</summary>
    /// <param name="key">The key.</param>
    /// <param name="credits">The credits.</param>
    /// <param name="price">The price.</param>
    [Theory]
    [InlineData("Bad Key", 5, 1)]
    [InlineData("ok", 0, 1)]
    [InlineData("ok", 1.5, 1)]
    [InlineData("ok", 5, 0)]
    public async Task A_bad_pack_is_refused(string key, double credits, double price)
    {
        var world = World();

        var reply = await SaveAsync(world, new { key, name = "Pack", credits, price });

        Calls.Problem(reply, HttpStatusCode.BadRequest);
        world.Host.SavedOffers.Should().BeEmpty();
    }

    /// <summary>No more packs are on sale than the client view holds.</summary>
    [Fact]
    public async Task A_seventh_active_pack_is_refused()
    {
        var world = World();
        for (var i = 1; i <= 6; i++)
        {
            Calls.Json(await SaveAsync(world, new { key = $"p{i}", name = "Pack", credits = 1, price = i }));
        }

        Calls.Problem(await SaveAsync(world, new { key = "p7", name = "Pack", credits = 1, price = 7 }), HttpStatusCode.Conflict);
    }

    /// <summary>The welcome gift is granted once, with a reference derived from the client.</summary>
    [Fact]
    public async Task The_welcome_gift_is_granted_once()
    {
        var world = World();
        await world.Plugin().HandleAsync(world.Call(HostRoutes.SellingSave, new { welcomeCredits = "25" }, null), CancellationToken.None);

        await world.ClientAsync(HostRoutes.Credits);
        await world.ClientAsync(HostRoutes.Credits);

        var grant = world.Http.Requests.Should().ContainSingle(r => r.Method == HttpMethod.Post).Which;
        var body = JsonDocument.Parse(grant.Body).RootElement;
        body.GetProperty("credits").GetInt32().Should().Be(25);
        body.GetProperty("kind").GetString().Should().Be("gift");
        body.GetProperty("reference").GetString().Should().Be($"welcome-{world.Owner[4..]}");
    }

    /// <summary>A client without a service reads the credits and is given nothing: the gift is for building a site.</summary>
    [Fact]
    public async Task A_client_without_a_service_gets_no_gift()
    {
        var world = World();
        world.Host.Services.Clear();
        await world.Plugin().HandleAsync(world.Call(HostRoutes.SellingSave, new { welcomeCredits = 5 }, null), CancellationToken.None);

        var view = Calls.Json(await world.ClientAsync(HostRoutes.Credits));

        view.GetProperty("balance").GetString().Should().Be("30");
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
        world.Store.Values.Should().NotContainKey(ClientCredits.WelcomeKey);
    }

    /// <summary>A gift the AI service could not take is tried again at the next visit.</summary>
    [Fact]
    public async Task A_failed_gift_is_tried_again()
    {
        var world = World();
        await world.Plugin().HandleAsync(world.Call(HostRoutes.SellingSave, new { welcomeCredits = 5 }, null), CancellationToken.None);
        world.Http.On(HttpMethod.Post, "/v1/key/panel/clients/", HttpStatusCode.ServiceUnavailable, "{}");

        await world.ClientAsync(HostRoutes.Credits);

        world.Store.Values.Should().NotContainKey(ClientCredits.WelcomeKey);
    }

    /// <summary>Without a connected panel the client reads that the AI is unavailable, and the old key record goes.</summary>
    [Fact]
    public async Task Without_a_connection_the_credits_are_unavailable()
    {
        var world = new Calls();
        world.Store.Values[ClientCredits.OldKeyRecord] = "{}";

        var view = Calls.Json(await world.ClientAsync(HostRoutes.Credits));

        view.GetProperty("unavailable").GetBoolean().Should().BeTrue();
        world.Store.Values.Should().NotContainKey(ClientCredits.OldKeyRecord);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A new site cannot be made before the panel was ever connected, because its owner prefix is unknown.</summary>
    [Fact]
    public async Task No_site_is_created_before_the_first_connection()
    {
        var world = new Calls();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, new { name = "Bakery", slug = "bakery" });

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("contact support");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A pack saved while not connected waits off sale.</summary>
    [Fact]
    public async Task A_pack_saved_while_disconnected_waits_off_sale()
    {
        var world = new Calls();
        world.AdminHostOverride = world.Host;

        var reply = Calls.Json(await SaveAsync(world, new { key = "p1", name = "Pack", credits = 1, price = 1 }));
        var rows = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.PacksRead, null, null), CancellationToken.None));

        reply.GetProperty("message").GetString().Should().Contain("once Sonik AI is connected");
        world.Host.Offers["p1"].Active.Should().BeFalse();
        rows.GetProperty("items")[0].GetProperty("state").GetString().Should().Be("On sale once connected");
    }
}
