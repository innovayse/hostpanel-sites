using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>
/// <c>site.preview-frame</c> and the frame origin: before the builder frames the preview, the site service is told the
/// client portal's origin when the site carries another one, and only then.
/// </summary>
public sealed class PreviewFrameOriginTests
{
    /// <summary>The setting key of the client portal address.</summary>
    private const string PortalSetting = "integration:innovayse-sites:clientPortalUrl";

    /// <summary>The path of the frame origin route of the test site.</summary>
    private static readonly string OriginPath = $"/api/v1/sites/{Calls.SiteId}/preview-frame-origin";

    /// <summary>A client world whose site carries a frame origin and whose host names a client portal.</summary>
    /// <param name="portal">The client portal address, or null for none.</param>
    /// <param name="carried">The origin the site carries, or null for none.</param>
    /// <returns>The prepared world.</returns>
    private static Calls World(string? portal, string? carried)
    {
        var world = new Calls();
        world.Settings[PortalSetting] = portal;
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        var site = world.SiteJson().Replace(
            "\"liveProdRelease\":null",
            $"\"liveProdRelease\":null,\"previewFrameOrigin\":{(carried is null ? "null" : $"\"{carried}\"")}",
            StringComparison.Ordinal);
        world.Http
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, site)
            .On(HttpMethod.Put, OriginPath, HttpStatusCode.NoContent)
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/preview-link", HttpStatusCode.OK,
                $$"""{"url":"https://{{Calls.PreviewDomain}}/_preview/enter?t=abc","expiresAt":"2026-11-01T00:05:00Z"}""");
        return world;
    }

    /// <summary>The requests the world received, as method and path.</summary>
    /// <param name="world">The world.</param>
    /// <returns>The requests.</returns>
    private static IEnumerable<string> Seen(Calls world) =>
        world.Http.Requests.Select(request => $"{request.Method} {request.Url.AbsolutePath}");

    /// <summary>A different or missing origin is set to the portal's, before the link, with only the origin in the body.</summary>
    /// <param name="carried">The origin the site carries.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("https://old-portal.example.test")]
    public async Task A_different_origin_is_set_before_the_link(string? carried)
    {
        var world = World("https://Portal.example.test:8443/client/", carried);

        var reply = await world.ClientAsync(HostRoutes.SitePreviewFrame);

        Calls.Json(reply).GetProperty("url").GetString().Should().StartWith($"https://{Calls.PreviewDomain}/");
        Seen(world).Should().Equal(
            $"GET /api/v1/sites/{Calls.SiteId}",
            $"PUT {OriginPath}",
            $"POST /api/v1/sites/{Calls.SiteId}/preview-link");
        var body = JsonDocument.Parse(world.Http.Requests.Single(request => request.Method == HttpMethod.Put).Body).RootElement;
        body.EnumerateObject().Select(member => member.Name).Should().Equal("origin");
        body.GetProperty("origin").GetString().Should().Be("https://portal.example.test:8443");
    }

    /// <summary>An origin the site already carries is not sent again.</summary>
    [Fact]
    public async Task An_equal_origin_is_not_sent()
    {
        var world = World("https://portal.example.test/client", "https://portal.example.test");

        await world.ClientAsync(HostRoutes.SitePreviewFrame);

        Seen(world).Should().NotContain($"PUT {OriginPath}");
    }

    /// <summary>No portal, or a portal on plain http, sends nothing and the frame still gets its link.</summary>
    /// <param name="portal">The client portal address, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("http://portal.example.test")]
    public async Task No_https_portal_sends_nothing(string? portal)
    {
        var world = World(portal, null);

        var reply = await world.ClientAsync(HostRoutes.SitePreviewFrame);

        Calls.Json(reply).GetProperty("url").GetString().Should().NotBeNull();
        Seen(world).Should().NotContain($"PUT {OriginPath}");
    }

    /// <summary>The link that opens the preview in a new tab never sets the origin.</summary>
    [Fact]
    public async Task The_new_tab_link_does_not_set_the_origin()
    {
        var world = World("https://portal.example.test", null);

        await world.ClientAsync(HostRoutes.SitePreviewLink);

        Seen(world).Should().NotContain($"PUT {OriginPath}");
    }

    /// <summary>A refused or failed origin gives a null frame address, no link, and a log line without the service's text.</summary>
    /// <param name="status">The site service's answer.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task A_failed_origin_gives_a_null_frame_and_no_link(HttpStatusCode status)
    {
        var world = World("https://portal.example.test", null);
        world.Http.On(HttpMethod.Put, OriginPath, status, "{\"type\":\"BOOM\",\"detail\":\"/srv/secret\"}");

        var reply = await world.ClientAsync(HostRoutes.SitePreviewFrame);

        Calls.Json(reply).GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
        Seen(world).Should().NotContain($"POST /api/v1/sites/{Calls.SiteId}/preview-link");
        world.Logs.Lines.Should().NotContain(line => line.Contains("/srv/secret", StringComparison.Ordinal));
    }
}
