using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Panel;

/// <summary>The owner's connection: the device session, its approval, the prefix it gives, and disconnecting.</summary>
public sealed class ConnectionRoutesTests
{
    /// <summary>The device code of the scripted session; a secret.</summary>
    private const string DeviceCode = "device-SECRET-code";

    /// <summary>A site list without sites.</summary>
    private const string NoSites = "{\"items\":[],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":0}";

    /// <summary>A world whose AI service opens a session and then answers a poll.</summary>
    /// <param name="poll">The poll's answer.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The world.</returns>
    private static Calls World(string poll, ManualTimeProvider time)
    {
        var world = new Calls { Time = time };
        world.Settings["integration:innovayse-sites:clientPortalUrl"] = "https://panel.example.test/client";
        world.Http
            .On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK, NoSites)
            .On(HttpMethod.Post, "/v1/panel-connect/sessions", HttpStatusCode.OK, $$"""
                {"deviceCode":"{{DeviceCode}}","userCode":"ABCD-EFGH","verificationUrl":"https://sonik.example.test/connect?code=ABCD-EFGH",
                 "expiresAt":"{{time.GetUtcNow().AddMinutes(10):O}}","pollSeconds":3}
                """)
            .On(HttpMethod.Post, "/v1/panel-connect/token", HttpStatusCode.OK, poll);
        return world;
    }

    /// <summary>The answer of an approved session.</summary>
    /// <param name="prefix">The prefix the server gives.</param>
    /// <returns>The JSON.</returns>
    private static string Approved(string prefix) =>
        $"{{\"status\":\"approved\",\"apiKey\":\"{Calls.PanelKey}\",\"ownerRefPrefix\":\"{prefix}\",\"organizationName\":\"Acme Hosting\"}}";

    /// <summary>Calls an admin route without a service.</summary>
    /// <param name="world">The world.</param>
    /// <param name="plugin">The plugin.</param>
    /// <param name="route">The route.</param>
    /// <returns>The reply's JSON as text.</returns>
    private static async Task<System.Text.Json.JsonElement> AdminAsync(Calls world, Sites.Application.SitesPlugin plugin, HostRoute route) =>
        Calls.Json(await plugin.HandleAsync(world.Call(route, null, null), CancellationToken.None));

    /// <summary>A session is shown with its code, approved on a later poll, and the key is kept encrypted only.</summary>
    [Fact]
    public async Task An_approved_session_connects_and_keeps_the_key_encrypted()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("hp1"), time);
        var plugin = world.Plugin();

        var started = await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        var waiting = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);
        time.Advance(TimeSpan.FromSeconds(4));
        var connected = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        started.GetProperty("url").GetString().Should().StartWith("https://sonik.example.test/connect");
        started.GetProperty("message").GetString().Should().Contain("ABCD-EFGH");
        waiting.GetProperty("state").GetString().Should().Be(ConnectionStates.Pending);
        waiting.GetProperty("userCode").GetString().Should().Be("ABCD-EFGH");
        connected.GetProperty("state").GetString().Should().Be(ConnectionStates.Connected);
        connected.GetProperty("organization").GetString().Should().Be("Acme Hosting");
        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("hp1");
        foreach (var text in new[] { started.GetRawText(), waiting.GetRawText(), connected.GetRawText(), world.AdminStore.Dump(), string.Join("\n", world.Logs.Lines) })
        {
            text.Should().NotContain(Calls.PanelKey).And.NotContain(DeviceCode);
        }
    }

    /// <summary>A prefix other than the one existing sites use refuses the connection and keeps no key.</summary>
    [Fact]
    public async Task A_prefix_that_would_orphan_sites_is_refused()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("acme"), time);
        world.Http.On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK,
            $"{{\"items\":[{world.SiteJson()}],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":1}}");
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        var refused = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        refused.GetProperty("state").GetString().Should().Be(ConnectionStates.PrefixConflict);
        refused.GetProperty("sitesPrefix").GetString().Should().Be("hp1");
        world.AdminStore.Values.Should().NotContainKey(PanelStore.ConnectionKey);
    }

    /// <summary>Without sites under the old prefix the server's prefix is taken.</summary>
    [Fact]
    public async Task A_new_prefix_is_taken_when_no_site_uses_the_old_one()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("acme"), time);
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        var connected = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        connected.GetProperty("state").GetString().Should().Be(ConnectionStates.Connected);
        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("acme");
    }

    /// <summary>A denied or expired session ends without a connection.</summary>
    /// <param name="status">The poll's status.</param>
    [Theory]
    [InlineData(ConnectionStates.Denied)]
    [InlineData(ConnectionStates.Expired)]
    public async Task An_ended_session_connects_nothing(string status)
    {
        var time = new ManualTimeProvider();
        var world = World($"{{\"status\":\"{status}\"}}", time);
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        var ended = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        ended.GetProperty("state").GetString().Should().Be(status);
        ended.GetProperty("connected").GetBoolean().Should().BeFalse();
    }

    /// <summary>A fresh installation names no previous prefix when it asks for a session.</summary>
    [Fact]
    public async Task A_fresh_installation_sends_no_previous_prefix()
    {
        var world = World("{\"status\":\"pending\"}", new ManualTimeProvider());

        await AdminAsync(world, world.Plugin(), HostRoutes.ConnectionStart);

        SessionRequest(world).TryGetProperty("previousPrefix", out _).Should().BeFalse();
    }

    /// <summary>The configured prefix is named when sites here were made under it.</summary>
    [Fact]
    public async Task The_prefix_of_existing_sites_is_sent()
    {
        var world = World("{\"status\":\"pending\"}", new ManualTimeProvider());
        world.Http.On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK,
            $"{{\"items\":[{world.SiteJson()}],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":1}}");

        await AdminAsync(world, world.Plugin(), HostRoutes.ConnectionStart);

        SessionRequest(world).GetProperty("previousPrefix").GetString().Should().Be("hp1");
    }

    /// <summary>The prefix of the last connection is named after a disconnect.</summary>
    [Fact]
    public async Task The_last_prefix_is_sent_after_a_disconnect()
    {
        var world = World("{\"status\":\"pending\"}", new ManualTimeProvider()).Connect("acme");
        var plugin = world.Plugin();
        await AdminAsync(world, plugin, HostRoutes.ConnectionDisconnect);

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);

        SessionRequest(world).GetProperty("previousPrefix").GetString().Should().Be("acme");
    }

    /// <summary>The body of the request that opened a session.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The JSON.</returns>
    private static System.Text.Json.JsonElement SessionRequest(Calls world) => System.Text.Json.JsonDocument
        .Parse(world.Http.Requests.Single(request => request.Method == HttpMethod.Post).Body)
        .RootElement;

    /// <summary>Without the client portal URL there is nothing to name the panel with.</summary>
    [Fact]
    public async Task Connecting_needs_the_client_portal_url()
    {
        var world = new Calls();

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.ConnectionStart, null, null), CancellationToken.None);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("Client portal URL");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>Disconnecting forgets the key and keeps the prefix the sites were made under.</summary>
    [Fact]
    public async Task Disconnecting_forgets_the_key_and_keeps_the_prefix()
    {
        var world = new Calls().Connect();

        await AdminAsync(world, world.Plugin(), HostRoutes.ConnectionDisconnect);

        world.AdminStore.Values.Should().NotContainKey(PanelStore.ConnectionKey);
        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("hp1");
    }

    /// <summary>The owner is warned when the balance is below the threshold or does not cover what clients hold.</summary>
    [Fact]
    public async Task The_balance_carries_its_warnings()
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Get, "/v1/key/panel", HttpStatusCode.OK, PanelJson.Account(50, 80));
        var plugin = world.Plugin();
        await plugin.HandleAsync(world.Call(HostRoutes.SellingSave, new { lowBalance = 100 }, null), CancellationToken.None);

        var account = await AdminAsync(world, plugin, HostRoutes.AdminAccount);

        account.GetProperty("balance").GetString().Should().Be("50");
        account.GetProperty("low").GetBoolean().Should().BeTrue();
        account.GetProperty("short").GetBoolean().Should().BeTrue();
        world.Http.Requests.Single().Headers["X-AI-Key"].Should().Be(Calls.PanelKey);
    }

    /// <summary>A world connected under <c>acme</c> whose account says what clients still hold, ready to approve another.</summary>
    /// <param name="prefix">The prefix of the approval.</param>
    /// <param name="soldUnspent">What clients hold, or null when the account cannot be read.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The world.</returns>
    private static Calls Departing(string prefix, decimal? soldUnspent, ManualTimeProvider time)
    {
        var world = World(Approved(prefix), time).Connect("acme");
        if (soldUnspent is { } held)
        {
            world.Http.On(HttpMethod.Get, "/v1/key/panel", HttpStatusCode.OK, PanelJson.Account(500, held));
        }

        return world;
    }

    /// <summary>Disconnects, opens a session and reads it once its wait passed.</summary>
    /// <param name="world">The world.</param>
    /// <param name="plugin">The plugin.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The connection.</returns>
    private static async Task<System.Text.Json.JsonElement> ReconnectAsync(Calls world, Sites.Application.SitesPlugin plugin, ManualTimeProvider time)
    {
        await AdminAsync(world, plugin, HostRoutes.ConnectionDisconnect);
        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        return await AdminAsync(world, plugin, HostRoutes.ConnectionRead);
    }

    /// <summary>Another account is not connected silently while clients hold credits, and is once the owner confirms.</summary>
    [Fact]
    public async Task Switching_away_from_unused_credits_needs_a_confirmation()
    {
        var time = new ManualTimeProvider();
        var world = Departing("other", 80, time);
        var plugin = world.Plugin();

        var held = await ReconnectAsync(world, plugin, time);

        held.GetProperty("state").GetString().Should().Be(ConnectionStates.SwitchConflict);
        held.GetProperty("previousOrganization").GetString().Should().Be("Acme Hosting");
        held.GetProperty("unusedCredits").GetString().Should().Be("80");
        world.AdminStore.Values.Should().NotContainKey(PanelStore.ConnectionKey);

        await AdminAsync(world, plugin, HostRoutes.ConnectionSwitch);

        world.AdminStore.Values.Should().ContainKey(PanelStore.ConnectionKey);
        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("other");
    }

    /// <summary>A second account approved while the first is still connected waits for the same confirmation.</summary>
    [Fact]
    public async Task Switching_while_connected_needs_a_confirmation()
    {
        var time = new ManualTimeProvider();
        var world = Departing("other", 80, time);
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        var held = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        held.GetProperty("state").GetString().Should().Be(ConnectionStates.SwitchConflict);
        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("acme");

        await AdminAsync(world, plugin, HostRoutes.ConnectionSwitch);

        world.AdminStore.Values[PanelStore.PrefixKey].Should().Be("other");
    }

    /// <summary>An account nothing is remembered of still waits for the confirmation, with no name or amount to show.</summary>
    [Fact]
    public async Task An_unremembered_account_counts_as_held_and_is_not_named()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("other"), time);
        world.AdminStore.Values[PanelStore.PrefixKey] = "acme";
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        var held = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        held.GetProperty("state").GetString().Should().Be(ConnectionStates.SwitchConflict);
        held.GetProperty("previousOrganization").GetString().Should().BeEmpty();
        held.GetProperty("unusedCredits").GetString().Should().BeEmpty();
    }

    /// <summary>An administrator who leaves while the approval is being answered does not lose the key, sent only once.</summary>
    [Fact]
    public async Task Leaving_during_the_poll_keeps_the_approval()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("hp1"), time);
        using var leave = new CancellationTokenSource();
        world.Http.On(HttpMethod.Post, "/v1/panel-connect/token", (_, _) =>
        {
            leave.Cancel();
            return Task.FromResult(FakeHttp.Json(HttpStatusCode.OK, Approved("hp1")));
        });
        var plugin = world.Plugin();
        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));

        try
        {
            await plugin.HandleAsync(world.Call(HostRoutes.ConnectionRead, null, null), leave.Token);
        }
        catch (OperationCanceledException)
        {
            // The reply has nobody to go to; what was stored is what counts.
        }

        var next = await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        next.GetProperty("state").GetString().Should().Be(ConnectionStates.Connected);
    }

    /// <summary>A disconnect waits for a read that is changing the connection, so no pack is left on sale after it.</summary>
    [Fact]
    public async Task A_disconnect_waits_for_a_read_that_is_connecting()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("hp1"), time).Connect();
        TwoPacks(world);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        world.Http.On(HttpMethod.Post, "/v1/panel-connect/token", (_, _) => answer.Task);
        await AdminAsync(world, world.Plugin(), HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));

        var read = AdminAsync(world, world.Plugin(), HostRoutes.ConnectionRead);
        var disconnect = AdminAsync(world, world.Plugin(), HostRoutes.ConnectionDisconnect);
        var waited = !disconnect.IsCompleted;
        answer.SetResult(FakeHttp.Json(HttpStatusCode.OK, Approved("hp1")));
        await Task.WhenAll(read, disconnect);

        waited.Should().BeTrue();
        world.AdminStore.Values.Should().NotContainKey(PanelStore.ConnectionKey);
        world.AdminHost.Offers.Values.Should().OnlyContain(offer => !offer.Active);
    }

    /// <summary>Credits that could not be read count as held.</summary>
    [Fact]
    public async Task An_unreadable_total_counts_as_held()
    {
        var time = new ManualTimeProvider();
        var world = Departing("other", null, time);

        var held = await ReconnectAsync(world, world.Plugin(), time);

        held.GetProperty("state").GetString().Should().Be(ConnectionStates.SwitchConflict);
    }

    /// <summary>The same organization, or a previous one with nothing held, connects with no question.</summary>
    /// <param name="prefix">The approval's prefix.</param>
    /// <param name="soldUnspent">What clients held.</param>
    [Theory]
    [InlineData("acme", 80)]
    [InlineData("other", 0)]
    public async Task Nothing_left_behind_connects_at_once(string prefix, int soldUnspent)
    {
        var time = new ManualTimeProvider();
        var world = Departing(prefix, soldUnspent, time);

        var connected = await ReconnectAsync(world, world.Plugin(), time);

        connected.GetProperty("state").GetString().Should().Be(ConnectionStates.Connected);
    }

    /// <summary>There is nothing to switch to without an approval held back.</summary>
    [Fact]
    public async Task A_switch_without_a_held_approval_is_refused()
    {
        var world = new Calls();

        var reply = await world.Plugin().HandleAsync(world.Call(HostRoutes.ConnectionSwitch, null, null), CancellationToken.None);

        Calls.Problem(reply, HttpStatusCode.Conflict);
    }

    /// <summary>Puts a pack on sale and a hidden one in the admin's catalogue.</summary>
    /// <param name="world">The world.</param>
    private static void TwoPacks(Calls world)
    {
        world.AdminHost.Offers["sold"] = new PluginOffer("sold", 1, "Sold", null, 5m, "USD", true, "/checkout/sold", "{\"credits\":5}");
        world.AdminHost.Offers["hidden"] = new PluginOffer("hidden", 2, "Hidden", null, 9m, "USD", false, "/checkout/hidden", "{\"credits\":9}");
    }

    /// <summary>Disconnecting takes the packs off sale; connecting again puts back those that were on sale.</summary>
    [Fact]
    public async Task Packs_are_off_sale_while_disconnected()
    {
        var time = new ManualTimeProvider();
        var world = World(Approved("hp1"), time).Connect();
        TwoPacks(world);
        var plugin = world.Plugin();

        await AdminAsync(world, plugin, HostRoutes.ConnectionDisconnect);
        await AdminAsync(world, plugin, HostRoutes.ConnectionDisconnect);

        world.AdminHost.Offers.Values.Should().OnlyContain(offer => !offer.Active);

        await AdminAsync(world, plugin, HostRoutes.ConnectionStart);
        time.Advance(TimeSpan.FromSeconds(4));
        await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        world.AdminHost.Offers["sold"].Active.Should().BeTrue();
        world.AdminHost.Offers["hidden"].Active.Should().BeFalse();
    }

    /// <summary>A host that refuses to hide a pack does not stop the disconnect, and the next read hides it.</summary>
    [Fact]
    public async Task Disconnecting_succeeds_when_a_pack_cannot_be_hidden()
    {
        var world = new Calls().Connect();
        TwoPacks(world);
        world.AdminHost.OfferSaveFailure = PluginHostAccessFailure.Unavailable;
        var plugin = world.Plugin();

        var reply = await AdminAsync(world, plugin, HostRoutes.ConnectionDisconnect);

        reply.GetProperty("message").GetString().Should().Contain("could not be taken off sale");
        world.AdminStore.Values.Should().NotContainKey(PanelStore.ConnectionKey);

        world.AdminHost.OfferSaveFailure = null;
        await AdminAsync(world, plugin, HostRoutes.ConnectionRead);

        world.AdminHost.Offers["sold"].Active.Should().BeFalse();
    }
}
