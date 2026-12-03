using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary><c>site.get</c>, <c>site.versions</c>, <c>site.publish</c> and <c>site.credits</c>.</summary>
public sealed class SiteReadPublishTests
{
    /// <summary>A page of versions as the site service answers it, JSON.</summary>
    private const string Versions = """
        {"items":[{"number":3,"message":"Bakery","status":"Built","releaseId":"r3","createdAt":"2026-10-31T10:00:00Z","commitSha":"abc"},
                  {"number":2,"message":"First","status":"Built","releaseId":"r2","createdAt":"2026-10-30T10:00:00Z","commitSha":"def"}],
         "pageNumber":1,"pageSize":20,"totalCount":2}
        """;

    /// <summary>A client world whose live service has a site, which the site service answers.</summary>
    /// <param name="livePreview">The release live on the preview, or null when nothing is on it.</param>
    /// <param name="owner">The owner the site names, or null for this client's own.</param>
    /// <returns>The prepared world.</returns>
    private static Calls WithSite(string? livePreview = "r3", string? owner = null)
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new
        {
            siteId = Calls.SiteId,
            prodKeyId = Guid.NewGuid(),
            state = "Ready",
            createdAt = DateTimeOffset.UnixEpoch,
        });
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson(livePreview, owner))
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK, Versions)
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.OK, "{\"number\":3,\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}")
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/versions/", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"versionNumber\":3,\"status\":\"Running\"}")
            .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":720.6,\"held\":0,\"available\":720.6,\"paused\":false}");
        return world;
    }

    /// <summary>The site shows only what the client needs.</summary>
    [Fact]
    public async Task The_site_shows_only_what_the_client_needs()
    {
        var world = WithSite();

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "hasSite", "status", "statusText", "name", "prodUrl", "domain", "nameservers", "lastVersion", "livePreview", "liveProd");
        site.GetProperty("statusText").GetString().Should().Be("Active");
        site.GetProperty("nameservers").EnumerateArray().Select(n => n.GetProperty("name").GetString()).Should().Equal("ns1.example.test", "ns2.example.test");
        site.GetRawText().Should().NotContain("preview.bakery").And.NotContain("u10").And.NotContain("sites-host").And.NotContain(Calls.SiteId.ToString()).And.NotContain(world.Owner).And.NotContain("SHA256");
    }

    /// <summary>The live address carries the configured port and stays on http only on a dev domain.</summary>
    [Fact]
    public async Task The_live_address_carries_the_configured_port_on_a_dev_domain()
    {
        var world = WithSite();
        world.Settings["integration:innovayse-sites:previewPort"] = "8088";

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("prodUrl").GetString().Should().Be("http://bakery.example.test:8088/");
    }

    /// <summary>A localhost domain, the one name a local frame may show, stays on plain http.</summary>
    [Fact]
    public async Task A_localhost_domain_stays_on_plain_http()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson().Replace("\"domain\":\"bakery.example.test\"", "\"domain\":\"bakery.localhost\"", StringComparison.Ordinal));

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("prodUrl").GetString().Should().Be("http://bakery.localhost/");
    }

    /// <summary>
    /// The live address names the release live, so a publish gives the frame a new address and the browser cannot show the page
    /// it cached for the old one; the release is escaped.
    /// </summary>
    [Fact]
    public async Task The_live_address_names_the_release_live()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson().Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r 4/5\"", StringComparison.Ordinal));

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("prodUrl").GetString().Should().Be("http://bakery.example.test/?release=r%204%2F5");
    }

    /// <summary>A site with no release live yet has its plain live address.</summary>
    [Fact]
    public async Task A_site_with_no_release_live_has_its_plain_address()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson(livePreview: null));

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("prodUrl").GetString().Should().Be("http://bakery.example.test/");
    }

    /// <summary>Without a site the service has none.</summary>
    [Fact]
    public async Task Without_a_site_the_service_has_none()
    {
        var world = new Calls();

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet));

        site.GetProperty("hasSite").GetBoolean().Should().BeFalse();
        site.GetProperty("status").GetString().Should().Be("none");
        site.GetProperty("statusText").GetString().Should().Be("Not created yet");
        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A record naming another owners site is not found.</summary>
    [Fact]
    public async Task A_record_naming_another_owners_site_is_not_found()
    {
        var world = WithSite(owner: "hp1:someoneelse");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteGet), HttpStatusCode.NotFound);
        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish), HttpStatusCode.NotFound);
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
    }

    /// <summary>Versions are paged and show number message status and time only.</summary>
    [Fact]
    public async Task Versions_are_paged_and_show_number_message_status_and_time_only()
    {
        var world = WithSite();

        var versions = Calls.Json(await world.ClientAsync(HostRoutes.SiteVersions, query: new() { ["page"] = ["2"] }));

        versions.GetArrayLength().Should().Be(2);
        versions[0].EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("number", "message", "status", "createdAt", "checks");
        world.Http.Requests.Last().PathAndQuery.Should().EndWith("versions?pageNumber=2&pageSize=20");
    }

    /// <summary>A repeated page reads the first page.</summary>
    /// <param name="first">The page number asked for the first time.</param>
    /// <param name="second">The page number asked for after it.</param>
    [Theory]
    [InlineData("1", "2")]
    [InlineData("2", "3")]
    public async Task A_repeated_page_reads_the_first_page(string first, string second)
    {
        var world = WithSite();

        await world.ClientAsync(HostRoutes.SiteVersions, query: new() { ["page"] = [first, second] });

        world.Http.Requests.Last().PathAndQuery.Should().EndWith("versions?pageNumber=1&pageSize=20");
    }

    /// <summary>A version on the preview or live shows where it is instead of built.</summary>
    [Fact]
    public async Task A_version_on_the_preview_or_live_shows_where_it_is_instead_of_built()
    {
        var world = WithSite(livePreview: "r3");

        var versions = Calls.Json(await world.ClientAsync(HostRoutes.SiteVersions));

        versions[0].GetProperty("status").GetString().Should().Be("On preview");
        versions[1].GetProperty("status").GetString().Should().Be("Built");
    }

    /// <summary>A published version shows live.</summary>
    [Fact]
    public async Task A_published_version_shows_live()
    {
        var world = WithSite(livePreview: "r3");
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson("r3").Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r3\"", StringComparison.Ordinal))
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK, Versions);

        var versions = Calls.Json(await world.ClientAsync(HostRoutes.SiteVersions));

        versions[0].GetProperty("status").GetString().Should().Be("Live");
        versions[1].GetProperty("status").GetString().Should().Be("Built");
    }

    /// <summary>Removing a version asks the service to delete exactly that number and answers with the confirmation.</summary>
    [Fact]
    public async Task Remove_version_deletes_the_number_the_form_sent()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Delete, $"/api/v1/sites/{Calls.SiteId}/versions/2", HttpStatusCode.NoContent);

        var reply = Calls.Json(await world.ClientAsync(HostRoutes.SiteVersionRemove, new { number = "2" }));

        reply.GetProperty("message").GetString().Should().Be("The version was removed.");
        world.Http.Requests.Last().Method.Should().Be(HttpMethod.Delete);
        world.Http.Requests.Last().PathAndQuery.Should().Be($"/api/v1/sites/{Calls.SiteId}/versions/2");
    }

    /// <summary>A version the service still uses stays, and the reader is told why in a sentence, never the service's code.</summary>
    [Fact]
    public async Task Remove_version_still_in_use_is_refused()
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Delete, $"/api/v1/sites/{Calls.SiteId}/versions/", HttpStatusCode.Conflict, "{\"type\":\"VERSION_IN_USE_CONFLICT\"}");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteVersionRemove, new { number = 3 }), HttpStatusCode.Conflict).Should().Contain("still in use");
    }

    /// <summary>A form that names no whole number from 1 up reaches no removal.</summary>
    [Fact]
    public async Task Remove_version_without_a_number_calls_nothing()
    {
        var world = WithSite();
        var before = world.Http.Requests.Count;

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteVersionRemove, new { number = "x" }), HttpStatusCode.BadRequest);

        world.Http.Requests.Skip(before).Should().NotContain(request => request.Method == HttpMethod.Delete);
    }

    /// <summary>Publish asks the service for exactly the version the caller saw.</summary>
    [Fact]
    public async Task Publish_publishes_the_version_the_caller_saw()
    {
        var world = WithSite();

        var reply = Calls.Json(await world.ClientAsync(HostRoutes.SitePublish, new { expectedVersion = 3 }));

        reply.GetProperty("message").GetString().Should().Contain("3");
        world.Http.Requests.Last().PathAndQuery.Should().Be($"/api/v1/sites/{Calls.SiteId}/versions/3/publish");
    }

    /// <summary>A button still showing a version the preview moved past is refused in the service's own check, with the sentence and in the reader's language.</summary>
    /// <param name="status">The upstream's status.</param>
    /// <param name="code">The upstream's code.</param>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "PUBLISH_STAGE_NOT_VERIFIED_CONFLICT")]
    [InlineData(HttpStatusCode.NotFound, "VERSION_NOT_FOUND")]
    public async Task Publish_of_a_stale_version_is_refused(HttpStatusCode status, string code)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/versions/", status, $"{{\"type\":\"{code}\"}}");

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish, new { expectedVersion = 2 }), HttpStatusCode.Conflict).Should().Contain("no longer");
        world.Http.Requests.Last().PathAndQuery.Should().Be($"/api/v1/sites/{Calls.SiteId}/versions/2/publish");
    }

    /// <summary>A call naming no version, or not a whole number from 1 up, reaches no publish.</summary>
    /// <param name="body">The body as JSON.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"expectedVersion":0}""")]
    [InlineData("""{"expectedVersion":"3"}""")]
    [InlineData("""{"expectedVersion":3.5}""")]
    public async Task Publish_naming_no_version_is_refused(string body)
    {
        var world = WithSite();

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish, JsonDocument.Parse(body).RootElement), HttpStatusCode.Conflict).Should().Contain("no longer");
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
    }

    /// <summary>Publish without anything on the preview is a sentence.</summary>
    [Fact]
    public async Task Publish_without_anything_on_the_preview_is_a_sentence()
    {
        var world = WithSite(livePreview: null);

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish, new { expectedVersion = 3 }), HttpStatusCode.Conflict).Should().Contain("preview");
        world.Http.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
    }

    /// <summary>Publish conflicts are sentences.</summary>
    /// <param name="code">The error code the upstream answers with.</param>
    /// <param name="word">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("DEPLOYMENT_IN_PROGRESS_CONFLICT", "already")]
    [InlineData("PUBLISH_RULE_REQUIRED_CONFLICT", "approv")]
    [InlineData("PUBLISH_NOT_BUILT_CONFLICT", "not ready")]
    public async Task Publish_conflicts_are_sentences(string code, string word)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/versions/", HttpStatusCode.Conflict, $"{{\"type\":\"{code}\"}}");

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish, new { expectedVersion = 3 }), HttpStatusCode.Conflict).Should().Contain(word);
    }

    /// <summary>A suspended live service cannot publish but can read.</summary>
    [Fact]
    public async Task A_suspended_live_service_cannot_publish_but_can_read()
    {
        var world = WithSite();
        world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePublish, new { expectedVersion = 3 }), HttpStatusCode.Conflict).Should().Contain("suspended");
        Calls.Json(await world.ClientAsync(HostRoutes.SiteGet)).GetProperty("hasSite").GetBoolean().Should().BeTrue();
    }

    /// <summary>Credits show whole available credits and the pause.</summary>
    [Fact]
    public async Task Credits_show_whole_available_credits_and_the_pause()
    {
        var world = WithSite();

        var credits = Calls.Json(await world.ClientAsync(HostRoutes.SiteCredits));

        credits.GetProperty("available").GetDecimal().Should().Be(720);
        credits.GetProperty("paused").GetBoolean().Should().BeFalse();
    }

    /// <summary>
    /// A service id that is not positive, or not one the host lists for the caller, is not found. A service of the caller
    /// without an AI site answers a note instead (<see cref="RouteDispatchTests"/>).
    /// </summary>
    /// <param name="serviceId">The service id the route is called with.</param>
    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("13")]
    public async Task A_service_that_is_not_a_positive_live_hosting_id_is_not_found(string serviceId)
    {
        var world = WithSite();

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteGet, serviceId: serviceId), HttpStatusCode.NotFound);
        world.Http.Requests.Should().BeEmpty();
    }
}
