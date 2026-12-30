using System.Net;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Panel;

/// <summary>How the owner's balances table names a client: by name, else by client number, else by short reference.</summary>
public sealed class ClientDirectoryTests
{
    /// <summary>A connected world whose AI service lists this client alone.</summary>
    /// <returns>The world.</returns>
    private static Calls World()
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Get, "/v1/key/panel/clients", HttpStatusCode.OK,
            $"{{\"items\":[{PanelJson.Client(world.Owner, 30m)}],\"page\":1,\"pageSize\":100,\"total\":1}}");
        world.Http.On(HttpMethod.Get, "/v1/key/panel/clients/", HttpStatusCode.OK, PanelJson.Client(world.Owner, 30m));
        world.Http.On(HttpMethod.Post, "/v1/key/panel/clients/", HttpStatusCode.OK, "{}");
        return world;
    }

    /// <summary>The label of the table's only row.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The label.</returns>
    private static async Task<string?> LabelAsync(Calls world)
    {
        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminClients, null, null), CancellationToken.None);
        return Calls.Json(reply).GetProperty("items")[0].GetProperty("client").GetString();
    }

    /// <summary>Delivers a pack to the test client, client number 12.</summary>
    /// <param name="world">The world.</param>
    /// <returns>A task.</returns>
    private static Task DeliverAsync(Calls world) => world.Plugin().OnInvoicePaidAsync(
        new InvoicePaidContext(
            42,
            12,
            Calls.TestClientRef,
            null,
            [new FulfilmentLine(7, "INNOVAYSE-SITES:CREDITS-500", "{\"credits\":500}", 1, 10m, "USD", null)],
            null,
            DateTimeOffset.UnixEpoch),
        CancellationToken.None);

    /// <summary>A client nothing is known of shows as the start of the reference.</summary>
    [Fact]
    public async Task An_unknown_client_shows_a_short_reference() =>
        (await LabelAsync(World())).Should().Be(OwnerRef.Hash(Calls.TestOwner)[..8]);

    /// <summary>A delivery names the client by number, a visit to the builder by name; no email is kept.</summary>
    [Fact]
    public async Task A_client_is_named_by_number_and_then_by_name()
    {
        var world = World();

        await DeliverAsync(world);
        var numbered = await LabelAsync(world);
        await world.ClientAsync(HostRoutes.Credits);
        var named = await LabelAsync(world);

        numbered.Should().Be("Client #12");
        named.Should().Be("Ada Client");
        world.AdminStore.Dump().Should().NotContain("ada@example.test");
    }
}
