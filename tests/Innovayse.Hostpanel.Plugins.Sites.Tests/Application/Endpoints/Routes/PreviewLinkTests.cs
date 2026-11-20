using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>
/// <c>site.preview-link</c>: the private preview opens in a new tab through a short-lived, single-use link the site service
/// signs, and the plugin hands the browser that link only when it opens the preview domain of the client's own site.
/// </summary>
public sealed class PreviewLinkTests
{
    /// <summary>A link that opens the preview domain of the test site.</summary>
    private const string GoodLink = "http://preview.bakery.example.test/?token=SECRET-TOKEN";

    /// <summary>A client world with a ready site whose preview the site service links to.</summary>
    /// <param name="url">The link the site service issues.</param>
    /// <param name="site">The site as the site service answers it, or null for the standard one.</param>
    /// <returns>The prepared world.</returns>
    private static Calls World(string url = GoodLink, string? site = null)
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, site ?? world.SiteJson())
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/preview-link", HttpStatusCode.OK, $$"""{"url":"{{url}}","expiresAt":"2026-11-19T10:00:00Z"}""");
        return world;
    }

    /// <summary>The link and its expiry are answered as they are, and the request goes to the one preview-link route.</summary>
    [Fact]
    public async Task The_link_and_its_expiry_are_answered_as_issued()
    {
        var world = World();

        var reply = await world.ClientAsync(HostRoutes.SitePreviewLink);

        var link = Calls.Json(reply);
        link.EnumerateObject().Select(member => member.Name).Should().BeEquivalentTo("url", "expiresAt");
        link.GetProperty("url").GetString().Should().Be(GoodLink);
        link.GetProperty("expiresAt").GetDateTimeOffset().Should().Be(DateTimeOffset.Parse("2026-11-19T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        world.Http.Requests.Select(request => $"{request.Method} {request.Url.AbsolutePath}").Should().Equal(
            $"GET /api/v1/sites/{Calls.SiteId}",
            $"POST /api/v1/sites/{Calls.SiteId}/preview-link");
    }

    /// <summary>A link on another port of the preview domain, and an https link, are accepted.</summary>
    /// <param name="url">The link the site service issues.</param>
    [Theory]
    [InlineData("http://preview.bakery.example.test:8088/?token=t")]
    [InlineData("https://preview.bakery.example.test/?token=t")]
    [InlineData("http://PREVIEW.bakery.example.test/?token=t")]
    public async Task A_link_of_the_preview_domain_is_accepted(string url)
    {
        var reply = await World(url).ClientAsync(HostRoutes.SitePreviewLink);

        Calls.Json(reply).GetProperty("url").GetString().Should().Be(url);
    }

    /// <summary>A link that does not open exactly the preview domain is refused and never reaches the browser or the log.</summary>
    /// <param name="url">The link the site service issues.</param>
    [Theory]
    [InlineData("http://evil.example.test/?token=SECRET-TOKEN")]
    [InlineData("http://bakery.example.test/?token=SECRET-TOKEN")]
    [InlineData("http://preview.bakery.example.test.evil.test/?token=SECRET-TOKEN")]
    [InlineData("http://user:pass@preview.bakery.example.test/?token=SECRET-TOKEN")]
    [InlineData("ftp://preview.bakery.example.test/?token=SECRET-TOKEN")]
    [InlineData("javascript:alert('SECRET-TOKEN')")]
    [InlineData("/relative?token=SECRET-TOKEN")]
    public async Task A_link_that_does_not_open_the_preview_domain_is_refused(string url)
    {
        var world = World(url);

        var reply = await world.ClientAsync(HostRoutes.SitePreviewLink);

        Calls.Problem(reply, HttpStatusCode.BadGateway).Should().Contain("not available");
        reply.Detail.Should().NotContain("SECRET-TOKEN");
        world.Logs.Lines.Should().NotContain(line => line.Contains("SECRET-TOKEN", StringComparison.Ordinal));
    }

    /// <summary>A plain http link is refused for a domain served on https.</summary>
    [Fact]
    public async Task A_plain_http_link_is_refused_for_a_public_domain()
    {
        var site = new Calls().SiteJson().Replace("bakery.example.test", "bakery.example.com", StringComparison.Ordinal);
        var world = World("http://preview.bakery.example.com/?token=t", site);

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePreviewLink), HttpStatusCode.BadGateway);
    }

    /// <summary>Without a preview domain on the site there is no preview, and the site service is not asked for a link.</summary>
    [Fact]
    public async Task Without_a_preview_domain_there_is_no_link_and_no_upstream_call()
    {
        var site = new Calls().SiteJson().Replace(",\"previewDomain\":\"preview.bakery.example.test\"", string.Empty, StringComparison.Ordinal);
        var world = World(site: site);

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePreviewLink), HttpStatusCode.Conflict).Should().Contain("not ready");

        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>A preview the site service says is not configured is the same sentence.</summary>
    [Fact]
    public async Task A_preview_the_sites_service_says_is_not_configured_is_a_sentence()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/preview-link", HttpStatusCode.Conflict, "{\"type\":\"PREVIEW_NOT_CONFIGURED_CONFLICT\"}");

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePreviewLink), HttpStatusCode.Conflict).Should().Contain("not ready");
    }

    /// <summary>Another failure of the sites service is the plain "not available" sentence, never its detail.</summary>
    [Fact]
    public async Task Another_failure_of_the_sites_service_is_the_plain_unavailable_sentence()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/preview-link", HttpStatusCode.InternalServerError, "{\"type\":\"BOOM\",\"detail\":\"/srv/secret\"}");

        var reply = await world.ClientAsync(HostRoutes.SitePreviewLink);

        Calls.Problem(reply, HttpStatusCode.BadGateway).Should().NotContain("/srv/secret");
    }

    /// <summary>A suspended hosting gets no link.</summary>
    [Fact]
    public async Task A_suspended_hosting_gets_no_link()
    {
        var world = World();
        world.Host.Services[0] = world.Host.Services[0] with { Status = PluginServiceStatus.Suspended };

        Calls.Problem(await world.ClientAsync(HostRoutes.SitePreviewLink), HttpStatusCode.Conflict).Should().Contain("suspended");

        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A service without a site, and a site that is another owner's, are not found.</summary>
    /// <param name="foreign">Whether the site belongs to another owner; otherwise the service has no site.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_service_without_a_site_or_with_another_owners_site_is_not_found(bool foreign)
    {
        var world = World();
        if (foreign)
        {
            world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson(owner: "hp1:someone-else"));
        }
        else
        {
            world.Store.Values.Clear();
        }

        var reply = await world.ClientAsync(HostRoutes.SitePreviewLink);

        Calls.Problem(reply, HttpStatusCode.NotFound);
        world.Http.Requests.Should().NotContain(request => request.Method == HttpMethod.Post);
    }

    /// <summary>The link, a credential, is never logged on the way to the browser.</summary>
    [Fact]
    public async Task The_link_is_never_logged()
    {
        var world = World();

        await world.ClientAsync(HostRoutes.SitePreviewLink);

        world.Logs.Lines.Should().NotContain(line => line.Contains("SECRET-TOKEN", StringComparison.Ordinal));
    }
}
