using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Security;

/// <summary>
/// Every route and hook, against upstreams that fail in every way and echo the keys back: no reply, event, stored
/// record, exception message or log line carries a key, a private key, an owner reference, a site id, an account user
/// or an internal address.
/// </summary>
public sealed class NoSecretLeakTests
{
    /// <summary>What must never reach a client: keys, private keys, the owner, the site id, upstream accounts, names and paths.</summary>
    private static readonly string[] Secrets =
    [
        PluginSettingsTests.SitesKey, PluginSettingsTests.AiKey, PluginSettingsTests.CreditsAiKey, "PRIVATE KEY", "FAKEKEY", FakeHostApi.PasswordPrefix, FulfilmentTestData.Owner,
        Calls.SiteId.ToString(), "u10", "sites.example.test", "ai.example.test", "/srv/secret",
    ];

    /// <summary>The upstream failures each test is run against.</summary>
    /// <returns>The failure names.</returns>
    public static TheoryData<string> Failures() => new() { "401", "500-echo", "timeout", "malformed", "sse-error", "refused" };

    /// <summary>A client world whose upstreams fail in the named way, echoing secrets where they can.</summary>
    /// <param name="failure">Which failure: <c>401</c>, <c>500-echo</c>, <c>timeout</c>, <c>malformed</c>, <c>sse-error</c> or <c>refused</c>.</param>
    /// <returns>The prepared world.</returns>
    private static Calls Hostile(string failure)
    {
        var world = new Calls();
        world.Settings["integration:innovayse-sites:upstreamTimeoutSeconds"] = "1";
        world.Settings["integration:innovayse-sites:creditsAiKey"] = PluginSettingsTests.CreditsAiKey;
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        var echo = $"{{\"type\":\"BOOM\",\"detail\":\"{PluginSettingsTests.SitesKey} {PluginSettingsTests.AiKey} {PluginSettingsTests.CreditsAiKey} /srv/secret u10\"}}";
        Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>> answer = failure switch
        {
            "401" => (_, _) => Task.FromResult(FakeHttp.Json(HttpStatusCode.Unauthorized, echo)),
            "500-echo" => (_, _) => Task.FromResult(FakeHttp.Json(HttpStatusCode.InternalServerError, echo)),
            "timeout" => SlowAsync,
            "refused" => (_, _) => throw new HttpRequestException(
                HttpRequestError.ConnectionError, "Connection refused (ai.example.test:5101) /srv/secret u10", new SocketException((int)SocketError.ConnectionRefused)),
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

    /// <summary>An answer that arrives after the plugin's upstream timeout.</summary>
    /// <param name="request">The request being answered.</param>
    /// <param name="ct">Cancels the wait when the plugin gives up.</param>
    /// <returns>An empty JSON 200, if it is ever reached.</returns>
    private static async Task<HttpResponseMessage> SlowAsync(SeenRequest request, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), ct);
        return FakeHttp.Json(HttpStatusCode.OK, "{}");
    }

    /// <summary>An upstream 200 answer carrying an event stream.</summary>
    /// <param name="payload">The raw SSE frames the stream holds.</param>
    /// <returns>The response, typed <c>text/event-stream</c>.</returns>
    private static HttpResponseMessage Sse(string payload)
    {
        var content = new StringContent(payload);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Everything a reply shows a client, as text, streams read to the end.</summary>
    /// <param name="reply">The plugin's reply.</param>
    /// <returns>The reply's text.</returns>
    private static async Task<string> TextOfAsync(PluginReply reply)
    {
        switch (reply.Kind)
        {
            case PluginReplyKind.Stream:
                var events = new List<string>();
                await foreach (var item in reply.Events!)
                {
                    events.Add($"{item.Name} {item.Data}");
                }

                return string.Join("\n", events);
            case PluginReplyKind.Json:
                return Calls.Json(reply).GetRawText();
            case PluginReplyKind.Problem:
                return $"{reply.Code} {reply.Detail}";
            default:
                return string.Empty;
        }
    }

    /// <summary>What the plugin's own server-side records may hold (the site id) but never a key.</summary>
    private static readonly string[] Keys = [PluginSettingsTests.SitesKey, PluginSettingsTests.AiKey, PluginSettingsTests.CreditsAiKey, "PRIVATE KEY", "FAKEKEY", FakeHostApi.PasswordPrefix];

    /// <summary>Asserts a text holds none of the secrets.</summary>
    /// <param name="text">What was shown, stored or logged.</param>
    /// <param name="where">Names the place, for the failure message.</param>
    /// <param name="secrets">The secrets to look for, or null for <see cref="Secrets"/>.</param>
    private static void ShouldNotLeak(string text, string where, string[]? secrets = null)
    {
        foreach (var secret in secrets ?? Secrets)
        {
            text.Should().NotContain(secret, where);
        }
    }

    /// <summary>No route leaks whatever the upstream does.</summary>
    /// <param name="failure">Which way the upstreams fail.</param>
    [Theory]
    [MemberData(nameof(Failures))]
    public async Task No_route_leaks_whatever_the_upstream_does(string failure)
    {
        foreach (var route in new[] { HostRoutes.SiteGet, HostRoutes.SiteVersions, HostRoutes.SitePublish, HostRoutes.SiteCredits, HostRoutes.ChatSend, HostRoutes.ChatHistory, HostRoutes.SiteCreate, HostRoutes.SitePreviewLink, HostRoutes.DashboardCredits })
        {
            var world = Hostile(failure);
            if (route == HostRoutes.SiteCreate)
            {
                world.Store.Values.Clear();
            }

            var body = route == HostRoutes.ChatSend ? (object)new { message = "Hi" } : new { name = "Bakery", slug = "bakery" };
            var text = await TextOfAsync(await world.Plugin().HandleAsync(world.Call(route, body, route == HostRoutes.DashboardCredits ? null : "10"), CancellationToken.None));

            ShouldNotLeak(text, $"{route} reply ({failure})");
            ShouldNotLeak(world.Store.Dump(), $"{route} store ({failure})", Keys);
            ShouldNotLeak(string.Join("\n", world.Logs.Lines), $"{route} logs ({failure})");
        }
    }

    /// <summary>
    /// A database password lives in memory for the call that creates the database: it reaches the site service and nothing
    /// else, on the way to a finished site and on the way to a failed preparing alike.
    /// </summary>
    /// <param name="prepareStatus">What the site service answers the preparing of the live environment.</param>
    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_database_password_reaches_the_sites_service_and_nothing_else(HttpStatusCode prepareStatus)
    {
        var world = new Calls();
        world.Http
            .On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK, "{\"items\":[],\"pageNumber\":1,\"pageSize\":100,\"totalCount\":0}")
            .On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Created, world.SiteJson())
            .On(HttpMethod.Put, $"/api/v1/sites/{Calls.SiteId}/targets/", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson())
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/prod/prepare", prepareStatus, prepareStatus == HttpStatusCode.NoContent ? null : $"{{\"detail\":\"{FakeHostApi.PasswordPrefix}0\"}}")
            .On(HttpMethod.Post, $"/api/v1/sites/{Calls.SiteId}/stage/prepare", HttpStatusCode.NoContent);

        var text = await TextOfAsync(await world.Plugin().HandleAsync(world.Call(HostRoutes.SiteCreate, new { name = "Bakery", slug = "bakery" }, "10"), CancellationToken.None));

        text.Should().NotContain(FakeHostApi.PasswordPrefix);
        world.Store.Dump().Should().NotContain(FakeHostApi.PasswordPrefix).And.NotContain("PRIVATE KEY");
        string.Join("\n", world.Logs.Lines).Should().NotContain(FakeHostApi.PasswordPrefix).And.NotContain("PRIVATE KEY");
        world.Http.Requests.Where(request => !request.Url.AbsolutePath.EndsWith("/prepare", StringComparison.Ordinal) && !request.Url.AbsolutePath.EndsWith("/targets/prod", StringComparison.Ordinal))
            .Should().OnlyContain(request => !request.Body.Contains(FakeHostApi.PasswordPrefix, StringComparison.Ordinal));
    }

    /// <summary>No hook or status line leaks whatever the upstream does.</summary>
    /// <param name="failure">Which way the upstreams fail.</param>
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

        ShouldNotLeak((await plugin.GetStatusAsync(CancellationToken.None)).Detail!, $"status ({failure})");
        ShouldNotLeak(string.Join("\n", world.Logs.Lines), $"hook logs ({failure})");
    }
}
