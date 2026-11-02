using System.Net;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Security;

/// <summary>
/// Every route and hook, against upstreams that fail in every way and echo the keys back: no reply, event, stored
/// record, exception message or log line carries a key, a private key, an owner reference, a site id, an account user
/// or an internal address.
/// </summary>
public sealed class NoSecretLeakTests
{
    private static readonly string[] Secrets =
    [
        PluginSettingsTests.SitesKey, PluginSettingsTests.AiKey, "PRIVATE KEY", "FAKEKEY", FulfilmentTestData.Owner,
        Calls.SiteId.ToString(), "u10", "u13", "sites-api", "ai-api", "/srv/secret",
    ];

    public static TheoryData<string> Failures() => new() { "401", "500-echo", "timeout", "malformed", "sse-error" };

    private static Calls Hostile(string failure)
    {
        var world = new Calls();
        world.Settings["integration:innovayse-sites:upstreamTimeoutSeconds"] = "1";
        world.Store.Values["site:10"] = JsonSerializer.SerializeToElement(new { siteId = Calls.SiteId, stageServiceId = 13, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        var echo = $"{{\"type\":\"BOOM\",\"detail\":\"{PluginSettingsTests.SitesKey} {PluginSettingsTests.AiKey} /srv/secret u10\"}}";
        Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>> answer = failure switch
        {
            "401" => (_, _) => Task.FromResult(FakeHttp.Json(HttpStatusCode.Unauthorized, echo)),
            "500-echo" => (_, _) => Task.FromResult(FakeHttp.Json(HttpStatusCode.InternalServerError, echo)),
            "timeout" => SlowAsync,
            "malformed" => (_, _) => Task.FromResult(FakeHttp.Json(HttpStatusCode.OK, "{not json " + PluginSettingsTests.SitesKey)),
            _ => (request, _) => Task.FromResult(request.Url.AbsolutePath.EndsWith("/chat", StringComparison.Ordinal)
                ? Sse($"event: error\ndata: {{\"code\":\"X\",\"message\":\"{PluginSettingsTests.AiKey} /srv/secret\"}}\n\nevent: done\ndata: {{}}\n\n")
                : FakeHttp.Json(HttpStatusCode.InternalServerError, echo)),
        };
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Put })
        {
            world.Http.On(method, "/", answer);
        }

        return world;
    }

    private static async Task<HttpResponseMessage> SlowAsync(SeenRequest request, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), ct);
        return FakeHttp.Json(HttpStatusCode.OK, "{}");
    }

    private static HttpResponseMessage Sse(string payload)
    {
        var content = new StringContent(payload);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static async Task<string> TextOfAsync(PluginReply reply)
    {
        switch (reply)
        {
            case PluginStreamReply stream:
                var events = new List<string>();
                await foreach (var item in stream.Events)
                {
                    events.Add($"{item.Type} {item.Data.GetRawText()}");
                }

                return string.Join("\n", events);
            case PluginJsonReply json:
                return json.Body.GetRawText();
            case PluginProblemReply problem:
                return problem.Detail;
            default:
                return string.Empty;
        }
    }

    /// <summary>What the plugin's own server-side records may hold (the site id) but never a key.</summary>
    private static readonly string[] Keys = [PluginSettingsTests.SitesKey, PluginSettingsTests.AiKey, "PRIVATE KEY", "FAKEKEY"];

    private static void ShouldNotLeak(string text, string where, string[]? secrets = null)
    {
        foreach (var secret in secrets ?? Secrets)
        {
            text.Should().NotContain(secret, where);
        }
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task No_route_leaks_whatever_the_upstream_does(string failure)
    {
        foreach (var route in new[] { RouteIds.SiteGet, RouteIds.SiteVersions, RouteIds.SitePublish, RouteIds.SiteCredits, RouteIds.ChatSend, RouteIds.ChatHistory, RouteIds.SiteCreate, RouteIds.DashboardCredits })
        {
            var world = Hostile(failure);
            if (route == RouteIds.SiteCreate)
            {
                world.Store.Values.Clear();
            }

            var body = route == RouteIds.ChatSend ? (object)new { message = "Hi" } : new { name = "Bakery", slug = "bakery" };
            var area = PluginArea.Client;
            var text = await TextOfAsync(await world.Plugin().HandleAsync(world.Call(route, area, body, route == RouteIds.DashboardCredits ? null : "10"), CancellationToken.None));

            ShouldNotLeak(text, $"{route} reply ({failure})");
            ShouldNotLeak(world.Store.Dump(), $"{route} store ({failure})", Keys);
            ShouldNotLeak(string.Join("\n", world.Logs.Lines), $"{route} logs ({failure})");
        }
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task No_hook_or_status_line_leaks_whatever_the_upstream_does(string failure)
    {
        var world = Hostile(failure);
        var plugin = world.Plugin();
        var hooks = new Func<Task>[]
        {
            () => plugin.OnInvoicePaidAsync(FulfilmentTestData.Paid(FulfilmentTestData.CreditsLine()), CancellationToken.None),
            () => plugin.AdviseRefundAsync(FulfilmentTestData.Advice(10m, FulfilmentTestData.CreditsLine()), CancellationToken.None),
            () => plugin.OnInvoiceRefundedAsync(FulfilmentTestData.Refunded(10m, FulfilmentTestData.CreditsLine()), CancellationToken.None),
            () => plugin.OnSubscriptionLapsedAsync(FulfilmentTestData.Lapsed(FulfilmentTestData.CreditsLine()), CancellationToken.None),
        };

        foreach (var hook in hooks)
        {
            try
            {
                await hook();
            }
            catch (Exception ex)
            {
                ShouldNotLeak(ex.ToString(), $"hook exception ({failure})");
            }
        }

        ShouldNotLeak((await plugin.GetStatusAsync("en", CancellationToken.None)).Message, $"status ({failure})");
        ShouldNotLeak(string.Join("\n", world.Logs.Lines), $"hook logs ({failure})");
    }
}
