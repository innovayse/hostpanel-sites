using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Routes;

/// <summary>The top line of the builder and the undo of a change.</summary>
public sealed class BuilderRoutesTests
{
    /// <summary>One version as the site service answers it.</summary>
    /// <param name="number">Its number.</param>
    /// <param name="release">Its release.</param>
    /// <returns>The JSON.</returns>
    private static string Version(int number, string release) =>
        $$"""{"number":{{number}},"status":"Built","releaseId":"{{release}}","createdAt":"2026-11-01T00:00:00Z"}""";

    /// <summary>A client world with a ready site, version 3 on the preview and version 2 live.</summary>
    /// <param name="deployment">The status of the newest prod deployment, or null for none.</param>
    /// <param name="liveRelease">The release live on prod; version 2's, unless the test makes the preview version live.</param>
    /// <param name="withPreviewDomain">Whether the site has a preview address.</param>
    /// <returns>The world.</returns>
    private static Calls World(string? deployment = "Succeeded", string liveRelease = "r2", bool withPreviewDomain = true)
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        var site = world.SiteJson().Replace("\"liveProdRelease\":null", $"\"liveProdRelease\":\"{liveRelease}\"", StringComparison.Ordinal);
        if (!withPreviewDomain)
        {
            site = site.Replace(",\"previewDomain\":\"preview.bakery.example.test\"", string.Empty, StringComparison.Ordinal);
        }

        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, site);
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.OK, Version(3, "r3"));
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r2", HttpStatusCode.OK, Version(2, "r2"));
        var items = deployment is null ? string.Empty : $$"""{"id":"{{Guid.NewGuid()}}","versionNumber":2,"status":"{{deployment}}"}""";
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/deployments", HttpStatusCode.OK, $$"""{"items":[{{items}}],"totalCount":0,"pageNumber":1,"pageSize":1}""");
        return world;
    }

    /// <summary>The compact top line and the live site's note are read from the same real state as the headline.</summary>
    [Fact]
    public async Task The_state_answers_the_parts_of_the_top_line_and_the_live_note()
    {
        var state = Calls.Json(await World().ClientAsync(HostRoutes.SiteState));

        state.GetProperty("name").GetString().Should().Be("Bakery");
        state.GetProperty("domain").GetString().Should().Be("bakery.example.test");
        state.GetProperty("liveText").GetString().Should().Be("Live: version 2");
        state.GetProperty("publishLabel").GetString().Should().Be("Publish version 3");
        state.GetProperty("previewNotes").EnumerateObject().Select(note => note.Name).Should().Equal("live");
        state.GetProperty("previewNotes").GetProperty("live").GetString().Should().Be("Live, version 2");
    }

    /// <summary>The admin can be shown inside the builder while a version is live and the host names an https portal; its note comes with it.</summary>
    /// <param name="portal">The client portal address, or null for none.</param>
    /// <param name="expected">Whether the admin can be shown.</param>
    [Theory]
    [InlineData("https://portal.example.test", true)]
    [InlineData("http://portal.example.test", false)]
    [InlineData(null, false)]
    public async Task The_admin_can_be_framed_only_by_an_https_portal(string? portal, bool expected)
    {
        var world = World();
        world.Settings["integration:innovayse-sites:clientPortalUrl"] = portal;

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.CanFrameAdmin).GetBoolean().Should().Be(expected);
        state.GetProperty("previewNotes").TryGetProperty("admin", out _).Should().Be(expected);
    }

    /// <summary>The preview's admin can be shown while the preview can be opened and the host names an https portal; its note comes with it.</summary>
    /// <param name="portal">The client portal address, or null for none.</param>
    /// <param name="withPreviewDomain">Whether the site has a preview address.</param>
    /// <param name="expected">Whether the admin can be shown.</param>
    [Theory]
    [InlineData("https://portal.example.test", true, true)]
    [InlineData("https://portal.example.test", false, false)]
    [InlineData("http://portal.example.test", true, false)]
    [InlineData(null, true, false)]
    public async Task The_preview_admin_can_be_framed_only_on_a_preview_by_an_https_portal(string? portal, bool withPreviewDomain, bool expected)
    {
        var world = World(withPreviewDomain: withPreviewDomain);
        world.Settings["integration:innovayse-sites:clientPortalUrl"] = portal;

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.CanFramePreviewAdmin).GetBoolean().Should().Be(expected);
        state.GetProperty("previewNotes").TryGetProperty("admin-preview", out var note).Should().Be(expected);
        if (expected)
        {
            note.GetString().Should().Be("What you save here changes only the preview. Publishing does not carry it to the live site. If the admin does not open, make a change in the chat first.");
        }
    }

    /// <summary>The preview can be opened while a version is on it and the site has a preview address.</summary>
    [Fact]
    public async Task The_preview_can_be_opened_while_a_version_is_on_it()
    {
        var state = Calls.Json(await World().ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.CanPreview).GetBoolean().Should().BeTrue();
    }

    /// <summary>With nothing on the preview, or no preview address on the site, there is nothing to open.</summary>
    /// <param name="withoutVersion">Whether no version holds the release live on the preview.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_preview_cannot_be_opened_without_a_version_or_a_preview_address(bool withoutVersion)
    {
        var world = World(withPreviewDomain: withoutVersion);
        if (withoutVersion)
        {
            world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.NotFound, "{\"type\":\"VERSION_NOT_FOUND\"}");
        }

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.CanPreview).GetBoolean().Should().BeFalse();
    }

    /// <summary>A service without a site has nothing to preview.</summary>
    [Fact]
    public async Task A_service_without_a_site_has_nothing_to_preview()
    {
        var world = new Calls();

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.CanPreview).GetBoolean().Should().BeFalse();
        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
    }

    /// <summary>A version older than any page of the list is still named, and no page of versions is read for it.</summary>
    [Fact]
    public async Task The_state_names_a_live_version_past_the_newest_hundred()
    {
        var world = World();

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty("liveText").GetString().Should().Be("Live: version 2");
        world.Http.Requests.Should().NotContain(request => request.PathAndQuery.Contains("/versions?", StringComparison.Ordinal));
    }

    /// <summary>A release no version holds shows as nothing live, not a failure.</summary>
    [Fact]
    public async Task The_state_reads_an_unknown_release_as_no_version()
    {
        var world = World();
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.NotFound, "{\"type\":\"VERSION_NOT_FOUND\"}");

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
    }

    /// <summary>The line names the site, the live version and the ready one, and publish is offered.</summary>
    [Fact]
    public async Task The_state_names_the_live_and_the_ready_version()
    {
        var state = Calls.Json(await World().ClientAsync(HostRoutes.SiteState));

        state.GetProperty("headline").GetString().Should().StartWith("Bakery · bakery.example.test · Live: version 2 · Ready to publish: version 3");
        state.GetProperty("canPublish").GetBoolean().Should().BeTrue();
        state.GetProperty("publishState").GetString().Should().Be("done");
        state.GetProperty("builderPath").GetString().Should().Be("/apps/innovayse-sites/services/10/builder");
    }

    /// <summary>
    /// The members a result card's conditions read exist on the wire under the names the card writes, and name the preview
    /// version: a renamed member would leave every card reading a field that is not there, and so never offering its button.
    /// </summary>
    [Fact]
    public async Task The_state_names_the_preview_version_under_the_fields_a_card_reads()
    {
        var state = Calls.Json(await World().ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.PublishVersion).GetInt32().Should().Be(3);
        state.GetProperty(BuilderStateFields.PreviewVersion).GetInt32().Should().Be(3);
        state.GetProperty(BuilderStateFields.PublishState).GetString().Should().Be("done");
        state.GetProperty(BuilderStateFields.PreviewState).GetString().Should().Be("done");
    }

    /// <summary>Once the preview version is the live one nothing is left to publish, but it is still the version on the preview.</summary>
    [Fact]
    public async Task The_state_has_no_publish_version_once_the_preview_version_is_live()
    {
        var world = World(liveRelease: "r3");

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.PublishVersion).ValueKind.Should().Be(JsonValueKind.Null);
        state.GetProperty(BuilderStateFields.PreviewVersion).GetInt32().Should().Be(3);
    }

    /// <summary>With no version on the preview a card's Undo has nothing to be about.</summary>
    [Fact]
    public async Task The_state_has_no_preview_version_when_no_version_is_on_the_preview()
    {
        var world = World();
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions/by-release/r3", HttpStatusCode.NotFound, "{\"type\":\"VERSION_NOT_FOUND\"}");

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty(BuilderStateFields.PreviewVersion).ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>A failed publish reads as failed, and one under way as running.</summary>
    /// <param name="deployment">The deployment's status.</param>
    /// <param name="expected">The state read.</param>
    [Theory]
    [InlineData("Running", "running")]
    [InlineData("Failed", "failed")]
    [InlineData("RolledBack", "failed")]
    [InlineData(null, "none")]
    public async Task The_publish_state_follows_the_newest_deployment(string? deployment, string expected)
    {
        var state = Calls.Json(await World(deployment).ClientAsync(HostRoutes.SiteState));

        state.GetProperty("publishState").GetString().Should().Be(expected);
    }

    /// <summary>Nothing is offered for publishing without a site.</summary>
    [Fact]
    public async Task Without_a_site_nothing_can_be_published()
    {
        var world = new Calls();

        var state = Calls.Json(await world.ClientAsync(HostRoutes.SiteState));

        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
        state.GetProperty("headline").GetString().Should().StartWith("No site yet");
    }

    /// <summary>Undo rolls the preview back, never the live site.</summary>
    [Fact]
    public async Task Undo_rolls_the_preview_back()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/rollback", HttpStatusCode.Created, $$"""{"id":"{{Guid.NewGuid()}}","versionNumber":2,"status":"Running"}""");

        var reply = Calls.Json(await world.ClientAsync(HostRoutes.SiteUndo, new { expectedVersion = 3 }));

        reply.GetProperty("message").GetString().Should().Contain("previous version");
        world.Http.Requests.Should().NotContain(request => request.Url.AbsolutePath.EndsWith("/prod/rollback", StringComparison.Ordinal));
        JsonDocument.Parse(world.Http.Requests.Last().Body).RootElement.GetProperty("expectedVersion").GetInt32().Should().Be(3);
    }

    /// <summary>A preview that moved past the change is a sentence, and an undo naming no version reaches no rollback.</summary>
    [Fact]
    public async Task Undo_of_a_stale_version_is_refused()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/rollback", HttpStatusCode.Conflict, """{"type":"ROLLBACK_VERSION_MOVED_CONFLICT"}""");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteUndo, new { expectedVersion = 2 }), HttpStatusCode.Conflict).Should().Contain("moved on");
        var posts = world.Http.Requests.Count(request => request.Method == HttpMethod.Post);

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteUndo, new { }), HttpStatusCode.Conflict).Should().Contain("moved on");
        world.Http.Requests.Count(request => request.Method == HttpMethod.Post).Should().Be(posts);
    }

    /// <summary>Nothing to go back to is a sentence, not a fault.</summary>
    [Fact]
    public async Task Undo_with_nothing_to_go_back_to_says_so()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/rollback", HttpStatusCode.Conflict, """{"code":"NOTHING_TO_ROLL_BACK"}""");

        Calls.Problem(await world.ClientAsync(HostRoutes.SiteUndo, new { expectedVersion = 3 }), HttpStatusCode.Conflict).Should().Contain("no earlier version");
    }
}
