using System.Net;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Sites.HostpanelPlugin.Tests;

/// <summary>
/// The status check: settings first, then whether both services take their keys. The host's status line is English;
/// the plugin's own admin overview reads the same check in the admin's language.
/// </summary>
public sealed class SitesPluginStatusTests
{
    private static SitesPlugin Plugin(FakeHttp http, Dictionary<string, string?>? values = null) =>
        new(PluginSettingsTests.Config(values ?? PluginSettingsTests.Valid()), http, NullLogger<SitesPlugin>.Instance, TimeProvider.System);

    private static FakeHttp Healthy() => new FakeHttp()
        .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
        .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":0,\"held\":0,\"available\":0,\"paused\":false}");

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

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "/api/v1/access/whoami", "innovayse-sites")]
    [InlineData(HttpStatusCode.Forbidden, "/internal/sites/credits/", "innovayse-ai")]
    public async Task A_refused_key_is_unavailable_naming_the_service(HttpStatusCode status, string path, string service)
    {
        var http = Healthy().On(HttpMethod.Get, path, status, "{\"type\":\"UNAUTHORIZED\"}");

        var report = await Plugin(http).GetStatusAsync(CancellationToken.None);

        report.Health.Should().Be(PluginHealth.Unavailable);
        report.Detail.Should().Contain(service).And.NotContain(PluginSettingsTests.SitesKey).And.NotContain(PluginSettingsTests.AiKey);
    }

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
        report.Detail.Should().Contain("innovayse-sites");
    }

    [Fact]
    public async Task The_hosts_status_line_is_the_english_check()
    {
        var plugin = Plugin(Healthy());

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        report.Should().Be(await plugin.CheckAsync("en", CancellationToken.None));
        report.Detail.Should().Be("Connected to innovayse-sites and innovayse-ai.");
    }
}
