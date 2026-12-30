using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests;

/// <summary>
/// The status check: settings first, then whether the site service takes its key and the AI service answers. The host's status line is English;
/// the plugin's own admin overview reads the same check in the admin's language.
/// </summary>
public sealed class SitesPluginStatusTests
{
    /// <summary>The plugin over a fake upstream.</summary>
    /// <param name="http">The fake upstreams the plugin calls.</param>
    /// <param name="values">The settings, or null for the valid ones.</param>
    /// <returns>The plugin.</returns>
    private static SitesPlugin Plugin(FakeHttp http, Dictionary<string, string?>? values = null) =>
        new(PluginSettingsTests.Config(values ?? PluginSettingsTests.Valid()), http, NullLogger<SitesPlugin>.Instance, TimeProvider.System, new EphemeralDataProtectionProvider(), new FakeStore());

    /// <summary>The site service taking its key and the AI service refusing a call without one, as its key routes do.</summary>
    /// <returns>The scripted upstream.</returns>
    private static FakeHttp Healthy() => new FakeHttp()
        .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
        .On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.Unauthorized, "{\"type\":\"AI_KEY_MISSING\"}");

    /// <summary>Both services answering is healthy in the overviews language.</summary>
    /// <param name="language">The caller's language code the sentence is written in.</param>
    /// <param name="text">A fragment the status text must contain.</param>
    [Theory]
    [InlineData("en", "Connected")]
    [InlineData("ru", "Подключено")]
    [InlineData("hy", "Միացված է")]
    public async Task Both_services_answering_is_healthy_in_the_overviews_language(string language, string text)
    {
        var report = await Plugin(Healthy()).CheckAsync(language, CancellationToken.None);

        report.Health.Should().Be(PluginHealth.Healthy);
        report.Detail.Should().Contain(text);
    }

    /// <summary>Invalid settings are an error naming the field and call nothing.</summary>
    [Fact]
    public async Task Invalid_settings_are_an_error_naming_the_field_and_call_nothing()
    {
        var values = PluginSettingsTests.Valid();
        values["integration:innovayse-sites:ownerPrefix"] = "BAD PREFIX";
        var http = Healthy();

        var report = await Plugin(http, values).GetStatusAsync(CancellationToken.None);

        report.Health.Should().Be(PluginHealth.Unavailable);
        report.Detail.Should().Contain("ownerPrefix").And.NotContain("BAD PREFIX");
        http.Requests.Should().BeEmpty();
    }

    /// <summary>A refused key is unavailable naming the service.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    /// <param name="path">The route of the service that refuses the key.</param>
    /// <param name="service">The service the report must name.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "/api/v1/access/whoami", "Site service")]
    [InlineData(HttpStatusCode.Forbidden, "/v1/key/sites/conversations/", "AI service")]
    public async Task A_refused_key_is_unavailable_naming_the_service(HttpStatusCode status, string path, string service)
    {
        var http = Healthy().On(HttpMethod.Get, path, status, "{\"type\":\"UNAUTHORIZED\"}");

        var report = await Plugin(http).GetStatusAsync(CancellationToken.None);

        report.Health.Should().Be(PluginHealth.Unavailable);
        report.Detail.Should().Contain(service).And.NotContain("innovayse").And.NotContain(PluginSettingsTests.SitesKey);
    }

    /// <summary>A service that does not answer is degraded.</summary>
    [Fact]
    public async Task A_service_that_does_not_answer_is_degraded()
    {
        var values = PluginSettingsTests.Valid();
        values["integration:innovayse-sites:upstreamTimeoutSeconds"] = "1";
        var http = Healthy().On(HttpMethod.Get, "/api/v1/access/whoami", async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return FakeHttp.Json(HttpStatusCode.OK, "{}");
        });

        var report = await Plugin(http, values).GetStatusAsync(CancellationToken.None);

        report.Health.Should().Be(PluginHealth.Degraded);
        report.Detail.Should().Contain("Site service").And.NotContain("innovayse");
    }

    /// <summary>The hosts status line is the english check.</summary>
    [Fact]
    public async Task The_hosts_status_line_is_the_english_check()
    {
        var plugin = Plugin(Healthy());

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        report.Should().Be(await plugin.CheckAsync("en", CancellationToken.None));
        report.Detail.Should().Be("Connected to the site service and the AI service.");
    }
}
