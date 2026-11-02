using System.Net;
using System.Text.Json;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Endpoints;

/// <summary>
/// <c>site.create</c>: binds the live service and a free stage account to a new site, gives each a deploy key the host
/// issues, and resumes after a failure without a second site or a dangling key.
/// </summary>
public sealed class SiteCreateTests
{
    private static readonly object Body = new { name = "Bakery", slug = "bakery" };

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

    [Fact]
    public async Task The_happy_path_makes_exactly_these_calls_in_order_and_stores_ready()
    {
        var world = World();

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Json(reply).GetProperty("hasSite").GetBoolean().Should().BeTrue();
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
        world.Store.Values["site:10"].GetProperty("state").GetString().Should().Be("Ready");
        world.Store.Values["stage-used:13"].GetProperty("prodServiceId").GetInt32().Should().Be(10);
    }

    [Fact]
    public async Task A_second_create_is_refused_without_upstream_calls()
    {
        var world = World();
        await world.ClientAsync(RouteIds.SiteCreate, Body);
        world.Http.Requests.Clear();
        world.Host.Calls.Clear();

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("already");
        world.Http.Requests.Should().BeEmpty();
        world.Host.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Without_a_free_stage_account_the_client_is_told_to_order_one()
    {
        var world = World();
        world.Host.Services.RemoveAll(service => service.Id == Calls.Stage);

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("stage").And.Contain("https://panel.example.test/store/ai-hosting");
        world.Http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task A_failure_after_the_site_exists_revokes_the_key_and_a_retry_resumes_without_a_second_site()
    {
        var world = World();
        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/stage", HttpStatusCode.InternalServerError);

        var failed = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Problem(failed, HttpStatusCode.BadGateway);
        world.Host.LiveKeys.Should().BeEmpty();
        world.Store.Values["site:10"].GetProperty("state").GetString().Should().Be("Creating");

        world.Http.On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/stage", HttpStatusCode.OK, world.SiteJson());
        world.Http.Requests.Clear();

        var retried = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Json(retried).GetProperty("hasSite").GetBoolean().Should().BeTrue();
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
        world.Host.LiveKeys.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("SITE_SLUG_EXISTS", "taken")]
    [InlineData("HOSTING_TARGET_SHARED_CONFLICT", "already")]
    public async Task Upstream_conflicts_are_sentences(string code, string word)
    {
        var world = World();
        var path = code == "SITE_SLUG_EXISTS" ? "/api/v1/sites" : $"/api/v1/sites/{Calls.SiteId}/targets/";
        world.Http.On(code == "SITE_SLUG_EXISTS" ? HttpMethod.Post : HttpMethod.Put, path, HttpStatusCode.Conflict, $"{{\"type\":\"{code}\"}}");

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain(word);
    }

    [Fact]
    public async Task A_host_that_refuses_ssh_access_is_a_sentence_and_nothing_dangles()
    {
        var world = World();
        world.Host.IssueFailure = PluginHostAccessFailure.NotAllowed;

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Problem(reply, HttpStatusCode.Conflict).Should().Contain("SSH");
        world.Host.LiveKeys.Should().BeEmpty();
    }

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

        var reply = await world.ClientAsync(RouteIds.SiteCreate, body);

        Calls.Problem(reply, HttpStatusCode.BadRequest);
        world.Http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task A_suspended_live_service_cannot_create()
    {
        var world = World();
        world.Host.Services[0] = world.Host.Services[0] with { Status = "Suspended" };

        Calls.Problem(await world.ClientAsync(RouteIds.SiteCreate, Body), HttpStatusCode.Conflict).Should().Contain("suspended");
    }

    [Fact]
    public async Task Private_keys_never_appear_in_the_reply_the_store_or_the_logs()
    {
        var world = World();

        var reply = await world.ClientAsync(RouteIds.SiteCreate, Body);

        Calls.Json(reply).GetRawText().Should().NotContain("PRIVATE KEY").And.NotContain("FAKEKEY");
        world.Store.Dump().Should().NotContain("PRIVATE KEY").And.NotContain("FAKEKEY");
        world.Logs.Lines.Should().NotContain(line => line.Contains("PRIVATE KEY") || line.Contains("FAKEKEY"));
    }
}
