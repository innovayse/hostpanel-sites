using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints;

/// <summary>
/// <c>site.create</c>: binds the live service and a free stage account to a new site, gives each a deploy key the host
/// issues, and resumes after a failure without a second site or a dangling key.
/// </summary>
public sealed class SiteCreateTests
{
    /// <summary>A valid create body: the site's display name and slug.</summary>
    private static readonly object Body = new { name = "Bakery", slug = "bakery" };

    /// <summary>A client world with a free stage account and an upstream that answers every create step.</summary>
    /// <returns>The prepared world.</returns>
    private static Calls World()
    {
        var world = new Calls();
        world.Http
            .On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK, "{\"items\":[],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":0}")
            .On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Created, world.SiteJson())
            .On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson());
        return world;
    }

    /// <summary>The happy path makes exactly these calls in order and stores ready.</summary>
    [Fact]
    public async Task The_happy_path_makes_exactly_these_calls_in_order_and_stores_ready()
    {
        var world = World();

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        Calls.Json(reply).GetProperty("message").GetString().Should().Contain("created");
        world.Http.Requests.Select(r => $"{r.Method} {r.Url.AbsolutePath}").Should().Equal(
            "GET /api/v1/sites",
            "POST /api/v1/sites",
            $"PUT /api/v1/sites/{Calls.SiteId}/targets/stage",
            $"PUT /api/v1/sites/{Calls.SiteId}/targets/prod",
            $"GET /api/v1/sites/{Calls.SiteId}");
        world.Host.Calls.Should().Equal($"issue:{Calls.Stage}", $"issue:{Calls.Prod}");
        var stageTarget = JsonDocument.Parse(world.Http.Requests[2].Body).RootElement;
        stageTarget.GetProperty("user").GetString().Should().Be("u13");
        stageTarget.GetProperty("domain").GetString().Should().Be("stage-bakery.example.test");
        stageTarget.GetProperty("privateKey").GetString().Should().Be(FakeHostApi.PrivateKey);
        JsonDocument.Parse(world.Http.Requests[1].Body).RootElement.GetProperty("ownerRef").GetString().Should().Be(world.Owner);
        world.Store.Json("site:10").GetProperty("state").GetString().Should().Be("Ready");
        world.Store.Json("stage-used:13").GetProperty("prodServiceId").GetInt32().Should().Be(10);
    }

    /// <summary>A second create is refused without upstream calls.</summary>
    [Fact]
    public async Task A_second_create_is_refused_without_upstream_calls()
    {
        var world = World();
        await world.ClientAsync(Routes.SiteCreate, Body);
        world.Http.Requests.Clear();
        world.Host.Calls.Clear();

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("already");
        world.Http.Requests.Should().BeEmpty();
        world.Host.Calls.Should().BeEmpty();
    }

    /// <summary>Without a free stage account the client is told to order one.</summary>
    [Fact]
    public async Task Without_a_free_stage_account_the_client_is_told_to_order_one()
    {
        var world = World();
        world.Host.Services.RemoveAll(service => service.Id == Calls.Stage);

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("stage").And.Contain("https://panel.example.test/store/ai-hosting");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A failure after the site exists revokes the key and a retry resumes without a second site.</summary>
    [Fact]
    public async Task A_failure_after_the_site_exists_revokes_the_key_and_a_retry_resumes_without_a_second_site()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/stage", HttpStatusCode.InternalServerError);

        var failed = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(failed, HttpStatusCode.BadGateway);
        world.Host.LiveKeys.Should().BeEmpty();
        world.Store.Json("site:10").GetProperty("state").GetString().Should().Be("Creating");

        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/stage", HttpStatusCode.OK, world.SiteJson());
        world.Http.Requests.Clear();

        var retried = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Json(retried).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
        world.Host.LiveKeys.Should().HaveCount(2);
    }

    /// <summary>
    /// A revoke that fails after a failed binding does not hide the binding's own failure: the client still gets the
    /// upstream sentence, and the revoke was tried.
    /// </summary>
    [Fact]
    public async Task A_failed_revoke_after_a_failed_binding_keeps_the_binding_failure()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/stage", HttpStatusCode.InternalServerError);
        world.Host.RevokeFailure = PluginHostAccessFailure.ServerUnavailable;

        var failed = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(failed, HttpStatusCode.BadGateway);
        world.Host.Calls.Should().Contain("revoke:13");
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

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain(word);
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
    public async Task Each_ssh_refusal_is_its_own_sentence_and_nothing_dangles(PluginHostAccessFailure failure, HttpStatusCode status, string word)
    {
        var world = World();
        world.Host.IssueFailure = failure;

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Problem(reply, status).Should().Contain(word);
        world.Host.LiveKeys.Should().BeEmpty();
    }

    /// <summary>A bad body is 400 without upstream calls.</summary>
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

        var reply = await world.ClientAsync(Routes.SiteCreate, body);

        Calls.Problem(reply, HttpStatusCode.BadRequest);
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A suspended live service cannot create.</summary>
    [Fact]
    public async Task A_suspended_live_service_cannot_create()
    {
        var world = World();
        world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };

        Calls.Problem(await world.ClientAsync(Routes.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("suspended");
    }

    /// <summary>Private keys never appear in the reply the store or the logs.</summary>
    [Fact]
    public async Task Private_keys_never_appear_in_the_reply_the_store_or_the_logs()
    {
        var world = World();

        var reply = await world.ClientAsync(Routes.SiteCreate, Body);

        Calls.Json(reply).GetRawText().Should().NotContain("PRIVATE KEY").And.NotContain("FAKEKEY");
        world.Store.Dump().Should().NotContain("PRIVATE KEY").And.NotContain("FAKEKEY");
        world.Logs.Lines.Should().NotContain(line => line.Contains("PRIVATE KEY") || line.Contains("FAKEKEY"));
    }
}
