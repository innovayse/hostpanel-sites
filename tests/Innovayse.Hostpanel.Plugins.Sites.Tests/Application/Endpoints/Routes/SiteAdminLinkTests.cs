using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>
/// <c>site.admin-link</c>: the owner opens the admin of the live site through a short-lived, single-use link the site service
/// signs for the address the host has on file, and the browser gets it only when it opens the client's own live domain.
/// </summary>
public sealed class SiteAdminLinkTests
{
    /// <summary>A link that opens the live domain of the test site.</summary>
    private const string GoodLink = "http://bakery.example.test/__admin/enter?token=SECRET-TOKEN";

    /// <summary>A link that opens the preview domain of the test site.</summary>
    private const string PreviewLink = "https://preview.bakery.example.test/__admin/enter?token=SECRET-TOKEN";

    /// <summary>The setting key of the client portal address.</summary>
    private const string PortalSetting = "integration:innovayse-sites:clientPortalUrl";

    /// <summary>The site service's route that names the origin allowed to frame the preview.</summary>
    private static readonly string FrameOriginRoute = $"/api/v1/sites/{Calls.SiteId}/preview-frame-origin";

    /// <summary>The site service's route that issues the link.</summary>
    private static readonly string Upstream = $"/api/v1/sites/{Calls.SiteId}/admin-link";

    /// <summary>A client world with a site that is live.</summary>
    /// <param name="url">The link the site service issues.</param>
    /// <param name="live">Whether a version is live.</param>
    /// <returns>The prepared world.</returns>
    private static Calls World(string url = GoodLink, bool live = true)
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        var site = live ? world.SiteJson().Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r2\"", StringComparison.Ordinal) : world.SiteJson();
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, site)
            .On(HttpMethod.Post, Upstream, HttpStatusCode.OK, $$"""{"url":"{{url}}","expiresAt":"2026-12-25T10:00:00Z"}""");
        return world;
    }

    /// <summary>The link is issued for the client's own address and answered as it is; neither is logged.</summary>
    [Fact]
    public async Task The_link_is_issued_for_the_clients_address_and_never_logged()
    {
        var world = World();

        var link = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminLink));

        link.GetProperty("url").GetString().Should().Be(GoodLink);
        var request = world.Http.Requests.Single(sent => sent.Method == HttpMethod.Post);
        request.Url.AbsolutePath.Should().Be(Upstream);
        request.Body.Should().Be("""{"email":"ada@example.test"}""");
        world.Logs.Lines.Should().NotContain(line => line.Contains("SECRET-TOKEN", StringComparison.Ordinal) || line.Contains("ada@", StringComparison.Ordinal));
    }

    /// <summary>The framed link is issued with the portal's origin, and it is not logged.</summary>
    [Fact]
    public async Task The_framed_link_names_the_portals_origin()
    {
        var world = World();
        world.Settings[PortalSetting] = "https://Portal.example.test:8443/client/";

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminFrame));

        frame.GetProperty("url").GetString().Should().Be(GoodLink);
        world.Http.Requests.Single(sent => sent.Method == HttpMethod.Post).Body
            .Should().Be("""{"email":"ada@example.test","frameOrigin":"https://portal.example.test:8443"}""");
        world.Logs.Lines.Should().NotContain(line => line.Contains("SECRET-TOKEN", StringComparison.Ordinal));
    }

    /// <summary>
    /// The preview's admin link names the preview environment and the portal's origin, after the portal is allowed to frame
    /// the preview; it opens the preview domain and is not logged.
    /// </summary>
    [Fact]
    public async Task The_preview_admin_link_is_framed_on_the_preview_domain()
    {
        var world = World(PreviewLink);
        world.Settings[PortalSetting] = "https://portal.example.test";
        world.Http.On(HttpMethod.Put, FrameOriginRoute, HttpStatusCode.NoContent);

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminPreviewFrame));

        frame.GetProperty("url").GetString().Should().Be(PreviewLink);
        world.Http.Requests.Where(sent => sent.Method != HttpMethod.Get).Select(sent => sent.Url.AbsolutePath)
            .Should().Equal(FrameOriginRoute, Upstream);
        world.Http.Requests.Single(sent => sent.Method == HttpMethod.Post).Body
            .Should().Be("""{"email":"ada@example.test","frameOrigin":"https://portal.example.test","environment":"stage"}""");
        world.Logs.Lines.Should().NotContain(line => line.Contains("SECRET-TOKEN", StringComparison.Ordinal));
    }

    /// <summary>
    /// Without an https portal, a version on the preview or an active hosting, the preview's admin answers no address and no
    /// link is issued.
    /// </summary>
    /// <param name="portal">The client portal address, or null for none.</param>
    /// <param name="onPreview">Whether a version is on the preview.</param>
    /// <param name="suspended">Whether the hosting is suspended.</param>
    [Theory]
    [InlineData(null, true, false)]
    [InlineData("http://portal.example.test", true, false)]
    [InlineData("https://portal.example.test", false, false)]
    [InlineData("https://portal.example.test", true, true)]
    public async Task A_preview_admin_that_cannot_be_framed_answers_no_address(string? portal, bool onPreview, bool suspended)
    {
        var world = World(PreviewLink);
        world.Settings[PortalSetting] = portal;
        if (!onPreview)
        {
            var site = world.SiteJson(livePreview: null);
            world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, site);
        }

        if (suspended)
        {
            world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };
        }

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminPreviewFrame));

        frame.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>A preview the portal could not be allowed to frame gets no link.</summary>
    [Fact]
    public async Task A_preview_that_cannot_be_allowed_to_be_framed_gets_no_admin_link()
    {
        var world = World(PreviewLink);
        world.Settings[PortalSetting] = "https://portal.example.test";
        world.Http.On(HttpMethod.Put, FrameOriginRoute, HttpStatusCode.InternalServerError, "{}");

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminPreviewFrame));

        frame.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>A preview admin link that opens another domain, the live one included, never reaches the browser.</summary>
    /// <param name="url">The link the site service issues.</param>
    [Theory]
    [InlineData(GoodLink)]
    [InlineData("https://evil.example.test/__admin/enter?token=SECRET-TOKEN")]
    public async Task A_preview_admin_link_to_another_domain_answers_no_address(string url)
    {
        var world = World(url);
        world.Settings[PortalSetting] = "https://portal.example.test";
        world.Http.On(HttpMethod.Put, FrameOriginRoute, HttpStatusCode.NoContent);

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminPreviewFrame));

        frame.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>Without an https portal, or before the first publish, the frame answers no address and no link is issued.</summary>
    /// <param name="portal">The client portal address, or null for none.</param>
    /// <param name="live">Whether a version is live.</param>
    [Theory]
    [InlineData(null, true)]
    [InlineData("http://portal.example.test", true)]
    [InlineData("https://portal.example.test", false)]
    public async Task An_admin_that_cannot_be_framed_answers_no_address(string? portal, bool live)
    {
        var world = World(live: live);
        world.Settings[PortalSetting] = portal;

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminFrame));

        frame.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>A framed link that opens another domain never reaches the browser.</summary>
    [Fact]
    public async Task A_framed_link_to_another_domain_answers_no_address()
    {
        var world = World("https://evil.example.test/__admin/enter?token=SECRET-TOKEN");
        world.Settings[PortalSetting] = "https://portal.example.test";

        var frame = Calls.Json(await world.ClientAsync(HostRoutes.SiteAdminFrame));

        frame.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>A link that does not open exactly the live domain is refused and never reaches the browser.</summary>
    /// <param name="url">The link the site service issues.</param>
    [Theory]
    [InlineData("http://evil.example.test/__admin/enter?token=SECRET-TOKEN")]
    [InlineData("http://preview.bakery.example.test/__admin/enter?token=SECRET-TOKEN")]
    [InlineData("http://user:pass@bakery.example.test/__admin/enter?token=SECRET-TOKEN")]
    [InlineData("javascript:alert('SECRET-TOKEN')")]
    public async Task A_link_that_does_not_open_the_live_domain_is_refused(string url)
    {
        var world = World(url);

        var reply = await world.ClientAsync(HostRoutes.SiteAdminLink);

        Calls.Problem(reply, HttpStatusCode.BadGateway);
        reply.Detail.Should().NotContain("SECRET-TOKEN");
    }

    /// <summary>Before the first publish there is no admin to open, and the site service is not asked for a link.</summary>
    [Fact]
    public async Task Before_the_first_publish_there_is_no_link_and_no_upstream_call()
    {
        var world = World(live: false);

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteAdminLink), HttpStatusCode.Conflict).Should().Contain("after you publish");

        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>What the site service refuses is told in a sentence.</summary>
    /// <param name="code">The site service's code.</param>
    /// <param name="sentence">A part of the sentence.</param>
    [Theory]
    [InlineData("SITE_NOT_LIVE_CONFLICT", "after you publish")]
    [InlineData("SITE_ADMIN_UNSUPPORTED_CONFLICT", "outside the builder")]
    public async Task A_refusal_of_the_sites_service_is_a_sentence(string code, string sentence)
    {
        var world = World();
        world.Http.On(HttpMethod.Post, Upstream, HttpStatusCode.Conflict, $$"""{"type":"{{code}}"}""");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteAdminLink), HttpStatusCode.Conflict).Should().Contain(sentence);
    }

    /// <summary>A suspended hosting, and a site that is another owner's, get no link.</summary>
    /// <param name="suspended">Whether the hosting is suspended; otherwise the site is another owner's.</param>
    /// <param name="status">The expected status.</param>
    [Theory]
    [InlineData(true, HttpStatusCode.Conflict)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task A_suspended_hosting_or_another_owners_site_gets_no_link(bool suspended, HttpStatusCode status)
    {
        var world = World();
        if (suspended)
        {
            world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };
        }
        else
        {
            world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson(owner: "hp1:someone-else"));
        }

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteAdminLink), status);

        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }
}
