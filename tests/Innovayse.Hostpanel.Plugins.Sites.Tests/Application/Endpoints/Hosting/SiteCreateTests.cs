using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Hosting;

/// <summary>
/// <c>site.create</c>: checks what the hosting can do first, then makes the live site and its private preview two websites of
/// the client's own account, each with a database, in steps that are recorded so a failed call is finished by the next one
/// without a second site, a second SSH key or a database nobody can open.
/// </summary>
public sealed class SiteCreateTests
{
    /// <summary>A valid create body: the site's display name and slug.</summary>
    private static readonly object Body = new { name = "Bakery", slug = "bakery" };

    /// <summary>The label of the live site's database, as the host is asked for it.</summary>
    private const string LiveLabel = HostingLayout.LiveDatabaseLabel;

    /// <summary>The label of the preview's database, as the host is asked for it.</summary>
    private const string PreviewLabel = HostingLayout.PreviewDatabaseLabel;

    /// <summary>A client world whose hosting offers everything and whose upstream answers every create step.</summary>
    /// <returns>The prepared world.</returns>
    private static Calls World()
    {
        var world = new Calls().Connect();
        world.Http
            .On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK, "{\"items\":[],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":0}")
            .On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Created, world.SiteJson())
            .On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/", HttpStatusCode.NoContent);
        return world;
    }

    /// <summary>The state the creation recorded for the service.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The state's name.</returns>
    private static string? State(Calls world) => world.Store.Json("site:10").GetProperty("state").GetString();

    /// <summary>The requests the upstream saw, as method and path.</summary>
    /// <param name="world">The world.</param>
    /// <returns>One entry per request, in order.</returns>
    private static IEnumerable<string> Seen(Calls world) => world.Http.Requests.Select(r => $"{r.Method} {r.Url.AbsolutePath}");

    /// <summary>The happy path makes exactly these calls in order and stores ready.</summary>
    [Fact]
    public async Task The_happy_path_makes_exactly_these_calls_in_order_and_stores_ready()
    {
        var world = World();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        Calls.Json(reply).GetProperty("message").GetString().Should().Contain("created");
        world.Host.Calls.Should().Equal(
            "capabilities:10",
            "issue:10",
            "website:bakery.example.test",
            "website:preview.bakery.example.test",
            $"database:{LiveLabel}",
            $"database:{PreviewLabel}");
        Seen(world).Should().Equal(
            "GET /api/v1/sites",
            "POST /api/v1/sites",
            $"PUT /api/v1/sites/{Calls.SiteId}/targets/prod",
            $"POST /api/v1/sites/{Calls.SiteId}/prod/prepare",
            $"POST /api/v1/sites/{Calls.SiteId}/stage/prepare",
            $"GET /api/v1/sites/{Calls.SiteId}");
        JsonDocument.Parse(world.Http.Requests[1].Body).RootElement.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
        State(world).Should().Be("Ready");
    }

    /// <summary>A host that reports a shared zone names the stage website with the SDK helper: one label joined to the stage label inside the zone.</summary>
    [Fact]
    public async Task A_shared_zone_names_the_stage_website_inside_the_zone()
    {
        var world = World();
        world.Host.Capabilities = world.Host.Capabilities with { SharedZones = ["example.test"] };

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        world.Host.Websites.Should().ContainKey("bakery-stage.example.test");
        world.Host.Websites.Should().NotContainKey(Calls.PreviewDomain);
        JsonDocument.Parse(world.Http.Requests[2].Body).RootElement.GetProperty("previewDomain").GetString().Should().Be("bakery-stage.example.test");
    }

    /// <summary>A host that reports no shared zone (an older host) keeps the name <c>preview.&lt;domain&gt;</c>.</summary>
    [Fact]
    public async Task Without_shared_zones_the_stage_website_keeps_the_preview_name()
    {
        var world = World();

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        world.Host.Websites.Should().ContainKey(Calls.PreviewDomain);
    }

    /// <summary>A domain outside every shared zone keeps <c>preview.&lt;domain&gt;</c>, as before.</summary>
    [Fact]
    public async Task A_domain_outside_the_shared_zones_keeps_the_preview_name()
    {
        var world = World();
        world.Host.Capabilities = world.Host.Capabilities with { SharedZones = ["other.test"] };

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        world.Host.Websites.Should().ContainKey("preview.bakery.example.test");
    }

    /// <summary>Each prepare carries the PHP command line the host reported for that environment's website, learned once at the websites step.</summary>
    [Fact]
    public async Task Each_prepare_carries_the_php_command_line_of_its_website()
    {
        var world = World();

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        var prepares = world.Http.Requests.Where(request => request.Url.AbsolutePath.EndsWith("/prepare", StringComparison.Ordinal)).ToList();
        prepares.Should().HaveCount(2);
        prepares.Should().AllSatisfy(request =>
            JsonDocument.Parse(request.Body).RootElement.GetProperty("phpCliPath").GetString().Should().StartWith("/usr/bin/php"));
        world.Host.Calls.Count(call => call.StartsWith("website:", StringComparison.Ordinal)).Should().Be(2);
    }

    /// <summary>The account is bound once, with its own domain and the preview domain, and the deploy key goes to the sites service.</summary>
    [Fact]
    public async Task The_target_carries_the_domain_the_preview_domain_and_the_key()
    {
        var world = World();

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        var target = JsonDocument.Parse(world.Http.Requests[2].Body).RootElement;
        target.GetProperty("host").GetString().Should().Be("sites-host");
        target.GetProperty("user").GetString().Should().Be("u10");
        target.GetProperty("domain").GetString().Should().Be("bakery.example.test");
        target.GetProperty("previewDomain").GetString().Should().Be(Calls.PreviewDomain);
        target.GetProperty("privateKey").GetString().Should().Be(FakeHostApi.PrivateKey);
        world.Host.LiveKeys.Values.Should().Equal(Calls.Prod);
    }

    /// <summary>The live site and the preview are two websites of the account, the highest PHP offered, document roots that may be links.</summary>
    [Fact]
    public async Task The_live_site_and_the_preview_are_two_websites_with_the_highest_php()
    {
        var world = World();
        world.Host.Capabilities = world.Host.Capabilities with { PhpVersions = ["7.4", "8.4", "8.2", "8.3"] };

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        var live = world.Host.Websites["bakery.example.test"];
        live.DocumentRoot.Should().Be("sites/live/current/public");
        live.PhpVersion.Should().Be("8.4");
        live.DocumentRootMayBeLink.Should().BeTrue();
        var preview = world.Host.Websites[Calls.PreviewDomain];
        preview.DocumentRoot.Should().Be("sites/preview/current/public");
        preview.PhpVersion.Should().Be("8.4");
        preview.DocumentRootMayBeLink.Should().BeTrue();
    }

    /// <summary>Each environment is prepared with the database the host created for it, live first.</summary>
    [Fact]
    public async Task Each_environment_is_prepared_with_its_own_database()
    {
        var world = World();

        await world.ClientAsync(HostRoutes.SiteCreate, Body);

        var live = JsonDocument.Parse(world.Http.Requests[3].Body).RootElement;
        var preview = JsonDocument.Parse(world.Http.Requests[4].Body).RootElement;
        live.GetProperty("databaseHost").GetString().Should().Be("db-host");
        live.GetProperty("databasePort").GetInt32().Should().Be(3306);
        live.GetProperty("databaseName").GetString().Should().Be(world.Host.Databases[LiveLabel].Name);
        live.GetProperty("databaseUser").GetString().Should().Be(world.Host.Databases[LiveLabel].Username);
        live.GetProperty("databasePassword").GetString().Should().StartWith(FakeHostApi.PasswordPrefix);
        preview.GetProperty("databaseName").GetString().Should().Be(world.Host.Databases[PreviewLabel].Name);
        preview.GetProperty("databasePassword").GetString().Should().NotBe(live.GetProperty("databasePassword").GetString());
    }

    /// <summary>A second create is refused without upstream calls.</summary>
    [Fact]
    public async Task A_second_create_is_refused_without_upstream_calls()
    {
        var world = World();
        await world.ClientAsync(HostRoutes.SiteCreate, Body);
        world.Http.Requests.Clear();
        world.Host.Calls.Clear();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("already");
        world.Http.Requests.Should().BeEmpty();
        world.Host.Calls.Should().BeEmpty();
    }

    /// <summary>A host that does not offer the hosting capability, or an account that lacks one, fails with one sentence before any side effect.</summary>
    /// <param name="case">What is missing: an older host, or SSH, websites or databases of the account.</param>
    [Theory]
    [InlineData("host")]
    [InlineData("ssh")]
    [InlineData("websites")]
    [InlineData("databases")]
    public async Task A_hosting_that_cannot_take_the_site_fails_with_one_sentence_before_any_side_effect(string @case)
    {
        var world = World();
        switch (@case)
        {
            case "host":
                world.HostOffersHosting = false;
                break;
            case "ssh":
                world.Host.Capabilities = world.Host.Capabilities with { Ssh = false };
                break;
            case "websites":
                world.Host.Capabilities = world.Host.Capabilities with { Websites = false };
                break;
            default:
                world.Host.Capabilities = world.Host.Capabilities with { Databases = false };
                break;
        }

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("cannot take the AI site");
        world.Host.Calls.Should().NotContain(call => call.StartsWith("issue", StringComparison.Ordinal));
        world.Host.LiveKeys.Should().BeEmpty();
        world.Http.Requests.Should().BeEmpty();
        world.Store.Values.Should().BeEmpty();
    }

    /// <summary>Without a PHP version of 8.3 or newer the client gets a sentence naming it, and nothing is touched.</summary>
    [Fact]
    public async Task Without_php_8_3_or_newer_the_client_gets_a_sentence_and_nothing_is_touched()
    {
        var world = World();
        world.Host.Capabilities = world.Host.Capabilities with { PhpVersions = ["7.4", "8.2"] };

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("PHP 8.3");
        world.Host.Calls.Should().Equal("capabilities:10");
        world.Http.Requests.Should().BeEmpty();
        world.Store.Values.Should().BeEmpty();
    }

    /// <summary>A refusal of the capability check itself is the host's reason, and nothing is touched.</summary>
    [Fact]
    public async Task A_refused_capability_check_answers_the_hosts_reason()
    {
        var world = World();
        world.Host.CapabilitiesFailure = PluginHostAccessFailure.NotAllowed;

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("support");
        world.Http.Requests.Should().BeEmpty();
        world.Host.LiveKeys.Should().BeEmpty();
    }

    /// <summary>A service without a domain cannot get a site.</summary>
    [Fact]
    public async Task A_service_without_a_domain_cannot_create()
    {
        var world = World();
        world.Host.Services[0] = world.Host.Services[0] with { Domain = null };

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("no domain");

        world.Host.Calls.Should().BeEmpty();
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A failure after the site exists revokes the key and a retry resumes without a second site.</summary>
    [Fact]
    public async Task A_failure_after_the_site_exists_revokes_the_key_and_a_retry_resumes_without_a_second_site()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.InternalServerError);

        var failed = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(failed, HttpStatusCode.BadGateway);
        world.Host.LiveKeys.Should().BeEmpty();
        State(world).Should().Be("Creating");

        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.OK, world.SiteJson());
        world.Http.Requests.Clear();

        var retried = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Json(retried).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        Seen(world).Should().NotContain("POST /api/v1/sites");
        world.Host.LiveKeys.Should().HaveCount(1);
    }

    /// <summary>
    /// A revoke that fails after a failed binding does not hide the binding's own failure: the client still gets the
    /// upstream sentence, and the revoke was tried.
    /// </summary>
    [Fact]
    public async Task A_failed_revoke_after_a_failed_binding_keeps_the_binding_failure()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.InternalServerError);
        world.Host.RevokeFailure = PluginHostAccessFailure.ServerUnavailable;

        var failed = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(failed, HttpStatusCode.BadGateway);
        world.Host.Calls.Should().Contain("revoke:10");
    }

    /// <summary>
    /// A key whose binding failed and whose revoke failed too is recorded before it was used, so the next attempt revokes it
    /// first: no issued key is left that the plugin does not know of.
    /// </summary>
    [Fact]
    public async Task A_key_whose_binding_and_revoke_failed_is_revoked_by_the_next_attempt()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.InternalServerError);
        world.Host.RevokeFailure = PluginHostAccessFailure.ServerUnavailable;

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.BadGateway);

        var orphan = world.Host.LiveKeys.Single().Key;
        world.Store.Json("site:10").GetProperty("prodKeyId").GetGuid().Should().Be(orphan);

        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.OK, world.SiteJson());
        world.Host.RevokeFailure = null;

        (await world.ClientAsync(HostRoutes.SiteCreate, Body)).Kind.Should().NotBe(PluginReplyKind.Problem);

        world.Host.LiveKeys.Should().NotContainKey(orphan);
        world.Host.LiveKeys.Should().HaveCount(1);
        world.Store.Json("site:10").GetProperty("prodKeyId").GetGuid().Should().Be(world.Host.LiveKeys.Single().Key);
    }

    /// <summary>
    /// A call the host cancels (its time limit for a plugin route) after the key was issued still revokes that key, on a
    /// token of its own, and the key stays recorded for the next attempt.
    /// </summary>
    [Fact]
    public async Task A_call_cancelled_after_the_key_was_issued_revokes_it_and_keeps_it_recorded()
    {
        var world = World();
        using var cancel = new CancellationTokenSource();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", (_, _) =>
        {
            cancel.Cancel();
            throw new OperationCanceledException(cancel.Token);
        });

        var call = () => world.Plugin().HandleAsync(world.Call(HostRoutes.SiteCreate, Body, "10"), cancel.Token);

        await call.Should().ThrowAsync<OperationCanceledException>();
        world.Host.Calls.Should().Equal("capabilities:10", "issue:10", "revoke:10");
        world.Host.LiveKeys.Should().BeEmpty();
        world.Store.Json("site:10").GetProperty("prodKeyId").ValueKind.Should().Be(JsonValueKind.String);
        State(world).Should().Be("Creating");
    }

    /// <summary>
    /// A website the host refuses leaves the creation targeted: the next call, which needs no body, issues no second key,
    /// sets no second target and makes no second site, and finishes the rest.
    /// </summary>
    [Fact]
    public async Task A_failure_at_the_websites_is_finished_by_the_next_call_from_where_it_stopped()
    {
        var world = World();
        world.Host.WebsiteFailure = PluginHostAccessFailure.Conflict;

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("another website");

        State(world).Should().Be("Targeted");
        world.Host.WebsiteFailure = null;
        world.Host.Calls.Clear();
        world.Http.Requests.Clear();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        world.Host.Calls.Should().Equal(
            "capabilities:10",
            "website:bakery.example.test",
            "website:preview.bakery.example.test",
            $"database:{LiveLabel}",
            $"database:{PreviewLabel}");
        Seen(world).Should().Equal(
            $"POST /api/v1/sites/{Calls.SiteId}/prod/prepare",
            $"POST /api/v1/sites/{Calls.SiteId}/stage/prepare",
            $"GET /api/v1/sites/{Calls.SiteId}");
        world.Host.LiveKeys.Should().HaveCount(1);
        State(world).Should().Be("Ready");
    }

    /// <summary>
    /// Between the calls the service reads as being set up, the builder offers the finish call, and that call needs no body:
    /// the name and the slug were taken by the first one.
    /// </summary>
    [Fact]
    public async Task Between_the_calls_the_service_reads_as_being_set_up()
    {
        var world = World();
        world.Host.WebsiteFailure = PluginHostAccessFailure.ServerUnavailable;
        await world.ClientAsync(HostRoutes.SiteCreate, Body);
        world.Host.WebsiteFailure = null;

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("hasSite").GetBoolean().Should().BeFalse();
        site.GetProperty("setupPending").GetBoolean().Should().BeTrue();
        site.GetProperty("status").GetString().Should().Be("settingUp");
        site.GetProperty("statusText").GetString().Should().Be("Being set up");
        site.TryGetProperty("message", out _).Should().BeFalse();
        site.GetProperty("finishLabel").GetString().Should().Be("Finish setup (step 2 of 4)");
        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));
        state.GetProperty("headline").GetString().Should().Be("Being set up");
        state.GetProperty("liveText").GetString().Should().Be("Being set up");
        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
        Calls.Json(await world.ClientAsync(HostRoutes.SiteCreate, "not json")).GetProperty("hasSite").GetBoolean().Should().BeTrue();
    }

    /// <summary>The finish button names the step the next call goes on from, so several presses read as progress (#83).</summary>
    /// <param name="state">How far the creation got.</param>
    /// <param name="step">The step named.</param>
    [Theory]
    [InlineData("Creating", 1)]
    [InlineData("Targeted", 2)]
    [InlineData("WebsitesReady", 3)]
    [InlineData("LivePrepared", 4)]
    public async Task The_finish_button_names_the_step_it_goes_on_from(string state, int step)
    {
        var world = World();
        world.Store.Values["site:10"] = $$"""{"siteId":"{{Calls.SiteId}}","stageServiceId":null,"stageKeyId":null,"prodKeyId":null,"state":"{{state}}","createdAt":"1970-01-01T00:00:00+00:00"}""";

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("finishLabel").GetString().Should().Be($"Finish setup (step {step} of 4)");
    }

    /// <summary>A failed preparing of the live site removes the fresh database; the retry makes a new one and carries on.</summary>
    [Fact]
    public async Task A_failed_prepare_removes_the_fresh_database_and_the_retry_makes_a_new_one()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/prod/prepare", HttpStatusCode.BadGateway);

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.BadGateway);

        world.Host.Databases.Should().BeEmpty();
        world.Host.Calls.Should().EndWith(new[] { $"database:{LiveLabel}", $"removeDatabase:{LiveLabel}" });
        State(world).Should().Be("WebsitesReady");

        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/prod/prepare", HttpStatusCode.NoContent);
        world.Host.Calls.Clear();

        Calls.Json(await world.ClientAsync(HostRoutes.SiteCreate)).GetProperty("hasSite").GetBoolean().Should().BeTrue();

        world.Host.Calls.Should().NotContain(call => call.StartsWith("website", StringComparison.Ordinal));
        world.Host.Databases.Keys.Should().BeEquivalentTo(LiveLabel, PreviewLabel);
    }

    /// <summary>
    /// A creation that stopped after the live site was prepared keeps it: the retry prepares the preview only, and does not
    /// touch the live database, whose password is gone.
    /// </summary>
    [Fact]
    public async Task A_failure_at_the_preview_keeps_the_prepared_live_site()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/prepare", HttpStatusCode.BadGateway);

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.BadGateway);

        State(world).Should().Be("LivePrepared");
        world.Host.Databases.Keys.Should().Equal(LiveLabel);
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/prepare", HttpStatusCode.NoContent);
        world.Host.Calls.Clear();
        world.Http.Requests.Clear();

        Calls.Json(await world.ClientAsync(HostRoutes.SiteCreate)).GetProperty("hasSite").GetBoolean().Should().BeTrue();

        world.Host.Calls.Should().Equal("capabilities:10", $"database:{PreviewLabel}");
        Seen(world).Should().Equal($"POST /api/v1/sites/{Calls.SiteId}/stage/prepare", $"GET /api/v1/sites/{Calls.SiteId}");
        world.Host.Databases.Keys.Should().BeEquivalentTo(LiveLabel, PreviewLabel);
    }

    /// <summary>
    /// A database an earlier attempt left behind answers no password, since the host returns it once: it is removed and made
    /// again, and the new one is what the environment is prepared with.
    /// </summary>
    [Fact]
    public async Task A_database_without_a_password_is_removed_and_made_again()
    {
        var world = World();
        var left = world.Host.Leave(LiveLabel);

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        world.Host.Calls.Should().ContainInOrder($"database:{LiveLabel}", $"removeDatabase:{LiveLabel}", $"database:{LiveLabel}");
        world.Host.Databases[LiveLabel].Id.Should().NotBe(left.Id);
        JsonDocument.Parse(world.Http.Requests[3].Body).RootElement.GetProperty("databasePassword").GetString().Should().StartWith(FakeHostApi.PasswordPrefix);
    }

    /// <summary>A refused database creation is the host's reason and leaves the creation at the websites.</summary>
    [Fact]
    public async Task A_database_the_host_refuses_is_the_hosts_reason()
    {
        var world = World();
        world.Host.DatabaseFailure = PluginHostAccessFailure.LimitReached;

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("databases");

        State(world).Should().Be("WebsitesReady");
    }

    /// <summary>A record stored by the version with a stage account starts over as creating, without a second site.</summary>
    [Fact]
    public async Task A_record_stored_as_stage_bound_starts_over_without_a_second_site()
    {
        var world = World();
        world.Store.Values["site:10"] = $$"""{"siteId":"{{Calls.SiteId}}","stageServiceId":13,"stageKeyId":null,"prodKeyId":null,"state":"StageBound","createdAt":"1970-01-01T00:00:00+00:00"}""";

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        Seen(world).Should().NotContain("POST /api/v1/sites");
        State(world).Should().Be("Ready");
    }

    /// <summary>Upstream conflicts are sentences.</summary>
    /// <param name="code">The error code the upstream answers with.</param>
    /// <param name="word">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("SITE_SLUG_EXISTS", "taken")]
    [InlineData("HOSTING_TARGET_SHARED_CONFLICT", "already")]
    public async Task Upstream_conflicts_are_sentences(string code, string word)
    {
        var world = World();
        var path = code == "SITE_SLUG_EXISTS" ? "/api/v1/sites" : $"/api/v1/sites/{Calls.SiteId}/targets/";
        world.Http.On(code == "SITE_SLUG_EXISTS" ? HttpMethod.Post : HttpMethod.Put, path, HttpStatusCode.Conflict, $"{{\"type\":\"{code}\"}}");

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain(word);
    }

    /// <summary>A client the site service has not admitted yet is told to contact support, not to try again, and the refusal is kept (#80).</summary>
    /// <param name="language">The caller's language.</param>
    /// <param name="word">A fragment of the sentence in that language.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("en", "contact support")]
    [InlineData("ru", "поддержку")]
    [InlineData("hy", "աջակցման")]
    public async Task A_client_not_on_the_launch_allow_list_is_told_to_contact_support(string language, string word)
    {
        var world = World();
        world.Http.On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Forbidden, "{\"type\":\"LAUNCH_ACCESS_FORBIDDEN\"}");

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body, language: language);

        Calls.Problem(reply, HttpStatusCode.Forbidden).Should().Contain(word).And.NotContainEquivalentOf("try again");
        world.Store.Values.Should().ContainKey("launch:10");
    }

    /// <summary>Each reason the host refuses SSH access is its own sentence and status, and nothing dangles.</summary>
    /// <param name="failure">Why the host refused.</param>
    /// <param name="status">The status the client gets.</param>
    /// <param name="word">A word of the English sentence for that reason.</param>
    [Theory]
    [InlineData(PluginHostAccessFailure.NotAllowed, HttpStatusCode.Conflict, "support")]
    [InlineData(PluginHostAccessFailure.NotFound, HttpStatusCode.NotFound, "not found")]
    [InlineData(PluginHostAccessFailure.Unavailable, HttpStatusCode.Conflict, "not active")]
    [InlineData(PluginHostAccessFailure.LimitReached, HttpStatusCode.Conflict, "SSH keys")]
    [InlineData(PluginHostAccessFailure.ServerUnavailable, HttpStatusCode.ServiceUnavailable, "try again")]
    [InlineData(PluginHostAccessFailure.InvalidRequest, HttpStatusCode.Conflict, "support")]
    [InlineData(PluginHostAccessFailure.Conflict, HttpStatusCode.Conflict, "another website")]
    public async Task Each_host_refusal_is_its_own_sentence_and_nothing_dangles(PluginHostAccessFailure failure, HttpStatusCode status, string word)
    {
        var world = World();
        world.Host.IssueFailure = failure;

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, Body);

        Calls.Problem(reply, status).Should().Contain(word);
        world.Host.LiveKeys.Should().BeEmpty();
    }

    /// <summary>A bad body is 400 without upstream calls and without an SSH key.</summary>
    /// <param name="body">The request body, as sent.</param>
    [Theory]
    [InlineData("{\"name\":\"\",\"slug\":\"bakery\"}")]
    [InlineData("{\"name\":\"Bakery\",\"slug\":\"Ba\"}")]
    [InlineData("{\"name\":\"Bakery\",\"slug\":\"-bakery\"}")]
    [InlineData("{\"name\":\"Bakery\",\"slug\":\"bakery_1\"}")]
    [InlineData("[]")]
    [InlineData("not json")]
    public async Task A_bad_body_is_400_without_upstream_calls(string body)
    {
        var world = World();

        var reply = await world.ClientAsync(HostRoutes.SiteCreate, body);

        Calls.Problem(reply, HttpStatusCode.BadRequest);
        world.Http.Requests.Should().BeEmpty();
        world.Host.Calls.Should().NotContain(call => call.StartsWith("issue", StringComparison.Ordinal));
    }

    /// <summary>A suspended live service cannot create.</summary>
    [Fact]
    public async Task A_suspended_live_service_cannot_create()
    {
        var world = World();
        world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("suspended");
    }

    /// <summary>The plugin, built as the host builds it but with a clock the test moves.</summary>
    /// <param name="world">The world.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The plugin.</returns>
    private static SitesPlugin Plugin(Calls world, ManualTimeProvider time) =>
        new(PluginSettingsTests.Config(world.Settings), world.Http, world.Logs.For<SitesPlugin>(), time, world.Protection, world.AdminStore);

    /// <summary>Makes the binding of the site's account spend the whole step budget of the creation.</summary>
    /// <param name="world">The world.</param>
    /// <param name="time">The clock the creation reads.</param>
    private static void SpendBudgetWhenTargeting(Calls world, ManualTimeProvider time) =>
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", (_, _) =>
        {
            time.Advance(SiteCreation.StepBudget);
            return Task.FromResult(FakeHttp.Json(HttpStatusCode.OK, world.SiteJson()));
        });

    /// <summary>A create call whose store spends the whole step budget on its first write, as a slow step would.</summary>
    /// <param name="world">The world.</param>
    /// <param name="time">The clock the creation reads.</param>
    /// <param name="body">The body, or null.</param>
    /// <returns>The call.</returns>
    private static PluginCall SlowCall(Calls world, ManualTimeProvider time, object? body)
    {
        var call = world.Call(HostRoutes.SiteCreate, body, "10");
        return new PluginCall
        {
            Area = call.Area,
            Method = call.Method,
            Route = call.Route,
            Language = call.Language,
            Caller = call.Caller,
            Host = call.Host,
            Store = new SlowStore(world.Store, time),
            RouteValues = call.RouteValues,
            Query = call.Query,
            Body = call.Body,
            ContentType = call.ContentType,
        };
    }

    /// <summary>
    /// A call that spends its budget while the key is issued and bound ends at that step: the site reads as being set up,
    /// the websites are not touched, and the next call, which needs no body, finishes with exactly one live key.
    /// </summary>
    [Fact]
    public async Task A_call_that_spends_its_budget_binding_the_account_stops_and_the_next_one_finishes()
    {
        var world = World();
        var time = new ManualTimeProvider();
        SpendBudgetWhenTargeting(world, time);
        var plugin = Plugin(world, time);

        var reply = Calls.Json(await plugin.HandleAsync(world.Call(HostRoutes.SiteCreate, Body, "10"), CancellationToken.None));

        reply.GetProperty("hasSite").GetBoolean().Should().BeFalse();
        reply.GetProperty("setupPending").GetBoolean().Should().BeTrue();
        reply.GetProperty("message").GetString().Should().Be("Setting up your site: step 2 of 4");
        State(world).Should().Be("Targeted");
        world.Host.Calls.Should().Equal("capabilities:10", "issue:10");
        world.Host.LiveKeys.Should().HaveCount(1);

        var finished = Calls.Json(await plugin.HandleAsync(world.Call(HostRoutes.SiteCreate, null, "10"), CancellationToken.None));

        finished.GetProperty("hasSite").GetBoolean().Should().BeTrue();
        State(world).Should().Be("Ready");
        world.Host.Calls.Count(call => call.StartsWith("issue", StringComparison.Ordinal)).Should().Be(1);
        world.Host.LiveKeys.Should().HaveCount(1);
    }

    /// <summary>
    /// A stale key is revoked and cleared from the record in one call, and when the budget is spent by then the new key is
    /// not issued in that call: the host sees the revoke only, the site reads as being set up so Finish setup shows, and the
    /// next call, which needs no body, issues exactly one key.
    /// </summary>
    [Fact]
    public async Task A_stale_key_is_revoked_and_cleared_and_the_new_key_is_issued_by_the_next_call()
    {
        var world = World();
        var time = new ManualTimeProvider();
        var stale = Guid.NewGuid();
        world.Host.LiveKeys[stale] = Calls.Prod;
        world.Store.Values["site:10"] = $$"""{"siteId":"{{Calls.SiteId}}","stageServiceId":null,"stageKeyId":null,"prodKeyId":"{{stale}}","state":"Creating","createdAt":"1970-01-01T00:00:00+00:00"}""";
        var plugin = Plugin(world, time);

        var reply = Calls.Json(await plugin.HandleAsync(SlowCall(world, time, null), CancellationToken.None));

        reply.GetProperty("hasSite").GetBoolean().Should().BeFalse();
        reply.GetProperty("setupPending").GetBoolean().Should().BeTrue();
        world.Host.Calls.Should().Equal("capabilities:10", "revoke:10");
        world.Host.LiveKeys.Should().BeEmpty();
        world.Store.Json("site:10").GetProperty("prodKeyId").ValueKind.Should().Be(JsonValueKind.Null);
        State(world).Should().Be("Creating");

        var finished = Calls.Json(await plugin.HandleAsync(world.Call(HostRoutes.SiteCreate, null, "10"), CancellationToken.None));

        finished.GetProperty("hasSite").GetBoolean().Should().BeTrue();
        world.Host.Calls.Count(call => call.StartsWith("issue", StringComparison.Ordinal)).Should().Be(1);
        world.Host.LiveKeys.Should().HaveCount(1);
    }

    /// <summary>
    /// A binding that fails again in the call after a resumed one still leaves no live key: the orphan of the first failure
    /// is revoked by the resumed call, and the key the failing call issued is revoked in turn.
    /// </summary>
    [Fact]
    public async Task A_failure_after_a_resumed_call_still_leaves_no_live_key()
    {
        var world = World();
        var time = new ManualTimeProvider();
        var plugin = Plugin(world, time);
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/prod", HttpStatusCode.InternalServerError);
        world.Host.RevokeFailure = PluginHostAccessFailure.ServerUnavailable;
        Calls.Problem(await plugin.HandleAsync(world.Call(HostRoutes.SiteCreate, Body, "10"), CancellationToken.None), HttpStatusCode.BadGateway);
        world.Host.LiveKeys.Should().HaveCount(1);
        world.Host.RevokeFailure = null;

        (await plugin.HandleAsync(SlowCall(world, time, Body), CancellationToken.None)).Kind.Should().NotBe(PluginReplyKind.Problem);
        world.Host.LiveKeys.Should().BeEmpty();

        Calls.Problem(await plugin.HandleAsync(world.Call(HostRoutes.SiteCreate, Body, "10"), CancellationToken.None), HttpStatusCode.BadGateway);

        world.Host.LiveKeys.Should().BeEmpty();
        State(world).Should().Be("Creating");
    }

    /// <summary>A plugin store that spends the whole step budget of the creation on its first write.</summary>
    /// <param name="inner">The store that keeps the values.</param>
    /// <param name="time">The clock the creation reads.</param>
    private sealed class SlowStore(FakeStore inner, ManualTimeProvider time) : IPluginStore
    {
        /// <summary>Whether the budget was spent already.</summary>
        private bool _spent;

        /// <inheritdoc />
        public Task<string?> GetAsync(string key, CancellationToken ct) => inner.GetAsync(key, ct);

        /// <inheritdoc />
        public Task SetAsync(string key, string value, CancellationToken ct)
        {
            if (!_spent)
            {
                _spent = true;
                time.Advance(SiteCreation.StepBudget);
            }

            return inner.SetAsync(key, value, ct);
        }

        /// <inheritdoc />
        public Task<bool> RemoveAsync(string key, CancellationToken ct) => inner.RemoveAsync(key, ct);
    }
}
