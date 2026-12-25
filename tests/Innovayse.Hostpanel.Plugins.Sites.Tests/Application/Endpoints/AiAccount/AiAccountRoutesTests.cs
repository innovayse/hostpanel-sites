using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.AiAccount;

/// <summary>The client's AI account: its state, connecting and replacing a key, and disconnecting it.</summary>
public sealed class AiAccountRoutesTests
{
    /// <summary>The route of the key check.</summary>
    private const string CheckPath = "/v1/key/sites/conversations/";

    /// <summary>A second well-formed key.</summary>
    private const string OtherKey = "aik_REPLACEMENT00123456789abcdefghijklmnopqrs-_";

    /// <summary>Reads the account of the test client.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The account's JSON.</returns>
    private static async Task<JsonElement> AccountAsync(Calls world) =>
        Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AiAccountGet, null, null), CancellationToken.None));

    /// <summary>Connects a key for the test client.</summary>
    /// <param name="world">The world.</param>
    /// <param name="body">The request body.</param>
    /// <returns>The reply.</returns>
    private static Task<PluginReply> ConnectAsync(Calls world, object body) =>
        world.Plugin().HandleAsync(world.Call(HostRoutes.AiAccountConnect, body, null), CancellationToken.None);

    /// <summary>A client with no key is shown the connection code and the address of the page where a key for it is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_client_without_a_key_is_shown_the_connection_code_and_the_key_page()
    {
        var world = new Calls();

        var account = await AccountAsync(world);

        account.GetProperty("hasKey").GetBoolean().Should().BeFalse();
        account.GetProperty("connected").GetBoolean().Should().BeFalse();
        account.GetProperty("code").GetString().Should().Be(world.Owner);
        account.GetProperty("apiKeysUrl").GetString().Should().Be($"{PluginSettingsTests.AiAccountUrl}/api-keys?scope={Uri.EscapeDataString(world.Owner)}");
        account.GetProperty("accountUrl").GetString().Should().Be(PluginSettingsTests.AiAccountUrl);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A key the AI service accepts for this client is stored encrypted, and only its prefix is shown.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task An_accepted_key_is_stored_encrypted_and_shown_by_its_prefix()
    {
        var world = new Calls();

        Calls.Json(await ConnectAsync(world, new { key = Calls.ClientKey }));
        var account = await AccountAsync(world);

        account.GetProperty("hasKey").GetBoolean().Should().BeTrue();
        account.GetProperty("connected").GetBoolean().Should().BeTrue();
        account.GetProperty("keyPrefix").GetString().Should().Be(Calls.ClientKey[..12]);
        account.GetProperty("connectedAt").GetDateTimeOffset().Should().BeAfter(DateTimeOffset.UnixEpoch);
        account.GetRawText().Should().NotContain(Calls.ClientKey);
        world.Store.Dump().Should().NotContain(Calls.ClientKey);
        world.Http.Requests.Should().HaveCount(2, "the key is checked when it is connected and when the account is read");
        world.Http.Requests.Should().OnlyContain(check =>
            check.Headers["X-AI-Key"] == Calls.ClientKey
            && check.PathAndQuery.Contains($"ownerRef={Uri.EscapeDataString(world.Owner)}", StringComparison.Ordinal));
    }

    /// <summary>A refused key is not stored, and the earlier one stays.</summary>
    /// <param name="status">What the AI service answers the check.</param>
    /// <param name="code">Its error code.</param>
    /// <param name="expected">A fragment of the sentence.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_INVALID", "not valid")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED", "revoked")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_EXPIRED", "expired")]
    [InlineData(HttpStatusCode.Forbidden, "AI_KEY_OWNER_FORBIDDEN", "another account")]
    public async Task A_refused_key_is_not_stored(HttpStatusCode status, string code, string expected)
    {
        var world = new Calls().Connect();
        var before = world.Store.Values[AiConnections.StoreKey];
        world.Http.On(HttpMethod.Get, CheckPath, status, $"{{\"type\":\"{code}\"}}");

        var reply = await ConnectAsync(world, new { key = OtherKey });

        Calls.Problem(reply, HttpStatusCode.BadRequest).Should().Contain(expected);
        world.Store.Values[AiConnections.StoreKey].Should().Be(before);
        string.Join("\n", world.Logs.Lines).Should().NotContain(OtherKey);
    }

    /// <summary>When the key cannot be checked it is not stored.</summary>
    /// <param name="status">What the AI service answers the check.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_key_that_cannot_be_checked_is_not_stored(HttpStatusCode status)
    {
        var world = new Calls();
        world.Http.On(HttpMethod.Get, CheckPath, status, "{}");

        var reply = await ConnectAsync(world, new { key = Calls.ClientKey });

        Calls.Problem(reply, HttpStatusCode.ServiceUnavailable);
        world.Store.Values.Should().BeEmpty();
    }

    /// <summary>Text that is no key is refused without asking the AI service.</summary>
    /// <param name="body">The request body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"key\":\"hello\"}")]
    [InlineData("{\"key\":5}")]
    [InlineData("not json")]
    public async Task Text_that_is_no_key_is_refused_without_asking(string body)
    {
        var world = new Calls();

        var reply = await ConnectAsync(world, body);

        Calls.Problem(reply, HttpStatusCode.BadRequest).Should().Be(Texts.Get(TextKeys.AiAccountBadKey, "en"));
        world.Http.Requests.Should().BeEmpty();
        world.Store.Values.Should().BeEmpty();
    }

    /// <summary>A new accepted key replaces the earlier one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_new_key_replaces_the_earlier_one()
    {
        var world = new Calls().Connect();

        Calls.Json(await ConnectAsync(world, new { key = OtherKey }));

        (await AccountAsync(world)).GetProperty("keyPrefix").GetString().Should().Be(OtherKey[..12]);
    }

    /// <summary>Disconnecting removes the stored key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Disconnecting_removes_the_key()
    {
        var world = new Calls().Connect();

        Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AiAccountDisconnect, null, null), CancellationToken.None));

        world.Store.Values.Should().NotContainKey(AiConnections.StoreKey);
        (await AccountAsync(world)).GetProperty("connected").GetBoolean().Should().BeFalse();
    }

    /// <summary>A stored key that does not read, here another client's, counts as not connected.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_key_stored_for_another_client_counts_as_not_connected()
    {
        var world = new Calls().Connect();
        world.ClientRef = "another-client-ref";

        (await AccountAsync(world)).GetProperty("connected").GetBoolean().Should().BeFalse();
    }

    /// <summary>
    /// A stored key the AI service refuses, revoked for example, is not shown as connected and says a new one is needed;
    /// it stays stored until the client replaces it.
    /// </summary>
    /// <param name="status">What the AI service answers the check.</param>
    /// <param name="code">Its error code.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_REVOKED")]
    [InlineData(HttpStatusCode.Unauthorized, "AI_KEY_EXPIRED")]
    [InlineData(HttpStatusCode.Forbidden, "AI_KEY_OWNER_FORBIDDEN")]
    public async Task A_stored_key_the_service_refuses_needs_a_new_key(HttpStatusCode status, string code)
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Get, CheckPath, status, $"{{\"type\":\"{code}\"}}");

        var account = await AccountAsync(world);

        account.GetProperty("connected").GetBoolean().Should().BeFalse();
        account.GetProperty("hasKey").GetBoolean().Should().BeTrue();
        account.GetProperty("keyRefused").GetBoolean().Should().BeTrue();
        account.GetProperty("statusText").GetString().Should().Be(Texts.Get(TextKeys.AiAccountKeyRefused, "en"));
        account.GetProperty("apiKeysUrl").GetString().Should().NotBeNullOrEmpty();
        world.Store.Values.Should().ContainKey(AiConnections.StoreKey);
    }

    /// <summary>An AI service that fails or limits the call does not make a stored key read as refused.</summary>
    /// <param name="status">What the AI service answers the check.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task A_stored_key_that_cannot_be_checked_stays_connected(HttpStatusCode status)
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Get, CheckPath, status, "{}");

        var account = await AccountAsync(world);

        account.GetProperty("connected").GetBoolean().Should().BeTrue();
        account.GetProperty("keyRefused").GetBoolean().Should().BeFalse();
    }

    /// <summary>An AI service that does not answer holds the page for a few seconds at most, and the key stays connected.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task A_silent_service_does_not_hold_the_page()
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Get, CheckPath, async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return FakeHttp.Json(HttpStatusCode.OK, null);
        });

        var account = await AccountAsync(world).WaitAsync(TimeSpan.FromSeconds(10));

        account.GetProperty("connected").GetBoolean().Should().BeTrue();
    }
}
