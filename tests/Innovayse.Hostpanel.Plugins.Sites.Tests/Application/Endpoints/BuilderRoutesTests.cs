using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints;

/// <summary>The top line of the builder and the undo of a change.</summary>
public sealed class BuilderRoutesTests
{
    /// <summary>A client world with a ready site, version 3 on stage and version 2 live.</summary>
    /// <param name="deployment">The status of the newest prod deployment, or null for none.</param>
    /// <returns>The world.</returns>
    private static Calls World(string? deployment = "Succeeded")
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, stageServiceId = 13, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson().Replace("\"liveProdRelease\":null", "\"liveProdRelease\":\"r2\"", StringComparison.Ordinal));
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/versions", HttpStatusCode.OK, """
            {"items":[{"number":3,"status":"Built","releaseId":"r3","createdAt":"2026-11-01T00:00:00Z"},{"number":2,"status":"Built","releaseId":"r2","createdAt":"2026-10-01T00:00:00Z"}],"totalCount":2,"pageNumber":1,"pageSize":100}
            """);
        var items = deployment is null ? string.Empty : $$"""{"id":"{{Guid.NewGuid()}}","versionNumber":2,"status":"{{deployment}}"}""";
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}/deployments", HttpStatusCode.OK, $$"""{"items":[{{items}}],"totalCount":0,"pageNumber":1,"pageSize":1}""");
        world.Http.On(HttpMethod.Get, "/internal/sites/credits", HttpStatusCode.OK, """{"available":1240.5,"paused":false}""");
        return world;
    }

    /// <summary>The compact top line and the preview's notes are read from the same real state as the headline.</summary>
    [Fact]
    public async Task The_state_answers_the_parts_of_the_top_line_and_the_preview_notes()
    {
        var state = Calls.Json(await World().ClientAsync(Routes.SiteState));

        state.GetProperty("name").GetString().Should().Be("Bakery");
        state.GetProperty("domain").GetString().Should().Be("bakery.example.test");
        state.GetProperty("liveText").GetString().Should().Be("Live: version 2");
        state.GetProperty("creditsText").GetString().Should().Be("1240 AI credits");
        state.GetProperty("publishLabel").GetString().Should().Be("Publish version 3");
        state.GetProperty("previewNotes").GetProperty("preview").GetString().Should().Be("Version 3, not live yet");
        state.GetProperty("previewNotes").GetProperty("live").GetString().Should().Be("Live, version 2");
    }

    /// <summary>The line names the site, the live version and the ready one, and publish is offered.</summary>
    [Fact]
    public async Task The_state_names_the_live_and_the_ready_version()
    {
        var state = Calls.Json(await World().ClientAsync(Routes.SiteState));

        state.GetProperty("headline").GetString().Should().StartWith("Bakery · bakery.example.test · Live: version 2 · Ready to publish: version 3");
        state.GetProperty("canPublish").GetBoolean().Should().BeTrue();
        state.GetProperty("publishState").GetString().Should().Be("done");
        state.GetProperty("builderPath").GetString().Should().Be("/client/apps/innovayse-sites/services/10/builder");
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
        var state = Calls.Json(await World(deployment).ClientAsync(Routes.SiteState));

        state.GetProperty("publishState").GetString().Should().Be(expected);
    }

    /// <summary>Nothing is offered for publishing without a site.</summary>
    [Fact]
    public async Task Without_a_site_nothing_can_be_published()
    {
        var world = new Calls();
        world.Http.On(HttpMethod.Get, "/internal/sites/credits", HttpStatusCode.OK, """{"available":5,"paused":false}""");

        var state = Calls.Json(await world.ClientAsync(Routes.SiteState));

        state.GetProperty("canPublish").GetBoolean().Should().BeFalse();
        state.GetProperty("headline").GetString().Should().StartWith("No site yet");
    }

    /// <summary>Undo rolls the stage back, never prod.</summary>
    [Fact]
    public async Task Undo_rolls_the_stage_back()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/rollback", HttpStatusCode.Created, $$"""{"id":"{{Guid.NewGuid()}}","versionNumber":2,"status":"Running"}""");

        var reply = Calls.Json(await world.ClientAsync(Routes.SiteUndo));

        reply.GetProperty("message").GetString().Should().Contain("previous version");
        world.Http.Requests.Should().NotContain(request => request.Url.AbsolutePath.EndsWith("/prod/rollback", StringComparison.Ordinal));
    }

    /// <summary>Nothing to go back to is a sentence, not a fault.</summary>
    [Fact]
    public async Task Undo_with_nothing_to_go_back_to_says_so()
    {
        var world = World();
        world.Http.On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/rollback", HttpStatusCode.Conflict, """{"code":"NOTHING_TO_ROLL_BACK"}""");

        Calls.Problem(await world.ClientAsync(Routes.SiteUndo), HttpStatusCode.Conflict).Should().Contain("no earlier version");
    }
}
