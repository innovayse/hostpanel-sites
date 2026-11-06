using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary><see cref="SitesApi"/>: the innovayse-sites calls, their headers and bodies, and how a refusal surfaces.</summary>
public sealed class SitesApiTests
{
    /// <summary>The innovayse-sites API key the client sends.</summary>
    private const string Key = "sk-SITES-SECRET";

    /// <summary>A site as innovayse-sites answers it, JSON.</summary>
    private const string SiteJson = """
        {"id":"0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d","slug":"bakery","displayName":"Bakery","ownerRef":"hp1:abc","status":"Active",
         "stage":{"host":"stage.example.test","port":22,"user":"st","domain":"st.example.test","hasKey":true,"keyFingerprint":"SHA256:x"},
         "prod":null,"lastVersionNumber":3,"liveStageRelease":"r3","liveProdRelease":null,
         "createdAt":"2026-10-31T10:00:00Z","updatedAt":"2026-10-31T10:00:00Z"}
        """;

    /// <summary>The id of the site in <see cref="SiteJson"/>.</summary>
    private static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The innovayse-sites client over a fake upstream.</summary>
    /// <param name="baseUrl">The configured base URL, with or without a trailing slash.</param>
    /// <returns>The client and the upstream it calls.</returns>
    private static (SitesApi Api, FakeHttp Http) Create(string baseUrl = "http://sites-api:8080/")
    {
        var http = new FakeHttp();
        return (new SitesApi(http, new UpstreamEndpoint(new Uri(baseUrl), Key, TimeSpan.FromSeconds(20))), http);
    }

    /// <summary>Every call sends the sites key and no other and joins the base without double slashes.</summary>
    [Fact]
    public async Task Every_call_sends_the_sites_key_and_no_other_and_joins_the_base_without_double_slashes()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{\"scopes\":[]}");

        await api.WhoAmIAsync(CancellationToken.None);

        var request = http.Requests.Single();
        request.Url.ToString().Should().Be("http://sites-api:8080/api/v1/access/whoami");
        request.Headers["X-Api-Key"].Should().Be(Key);
        request.Headers.Should().NotContainKey("X-Service-Key");
        http.ClientNames.Should().Equal(SitesApi.ClientName);
    }

    /// <summary>Create posts camel case with the owner normalised.</summary>
    [Fact]
    public async Task Create_posts_camel_case_with_the_owner_normalised()
    {
        var (api, http) = Create("http://sites-api:8080");
        http.On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Created, SiteJson);

        var site = await api.CreateSiteAsync("bakery", "Bakery", " HP1:ABC ", CancellationToken.None);

        site.Id.Should().Be(SiteId);
        site.Stage!.Host.Should().Be("stage.example.test");
        var body = JsonDocument.Parse(http.Requests.Single().Body).RootElement;
        body.GetProperty("slug").GetString().Should().Be("bakery");
        body.GetProperty("displayName").GetString().Should().Be("Bakery");
        body.GetProperty("ownerRef").GetString().Should().Be("hp1:abc");
    }

    /// <summary>List by owner get versions targets and publish use the documented routes.</summary>
    [Fact]
    public async Task List_by_owner_get_versions_targets_and_publish_use_the_documented_routes()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/api/v1/sites", HttpStatusCode.OK, $"{{\"items\":[{SiteJson}],\"pageNumber\":1,\"pageSize\":100,\"totalPages\":1,\"totalCount\":1}}");
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", HttpStatusCode.OK, SiteJson);
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}/versions", HttpStatusCode.OK,
            "{\"items\":[{\"number\":3,\"message\":\"Bakery\",\"status\":\"Built\",\"releaseId\":\"r3\",\"createdAt\":\"2026-10-31T10:00:00Z\"}],\"pageNumber\":2,\"pageSize\":10,\"totalPages\":2,\"totalCount\":11}");
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/targets/stage", HttpStatusCode.OK, SiteJson);
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/versions/3/publish", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"versionNumber\":3,\"status\":\"Running\"}");

        (await api.ListSitesAsync("HP1:abc", CancellationToken.None)).Should().ContainSingle();
        (await api.GetSiteAsync(SiteId, CancellationToken.None)).LastVersionNumber.Should().Be(3);
        var versions = await api.ListVersionsAsync(SiteId, 2, 10, CancellationToken.None);
        await api.SetTargetAsync(SiteId, SiteTarget.Stage, new TargetBody("h", 22, "u", "d.example.test", "KEY"), CancellationToken.None);
        (await api.PublishAsync(SiteId, 3, CancellationToken.None)).VersionNumber.Should().Be(3);
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/stage/rollback", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"versionNumber\":2,\"status\":\"Running\"}");
        await api.RollbackStageAsync(SiteId, 3, CancellationToken.None);

        versions.Items.Single().ReleaseId.Should().Be("r3");
        versions.TotalCount.Should().Be(11);
        http.Requests.Select(r => $"{r.Method} {r.PathAndQuery}").Should().Equal(
            "GET /api/v1/sites?ownerRef=hp1%3Aabc&pageNumber=1&pageSize=100",
            $"GET /api/v1/sites/{SiteId}",
            $"GET /api/v1/sites/{SiteId}/versions?pageNumber=2&pageSize=10",
            $"PUT /api/v1/sites/{SiteId}/targets/stage",
            $"POST /api/v1/sites/{SiteId}/versions/3/publish",
            $"POST /api/v1/sites/{SiteId}/stage/rollback");
        JsonDocument.Parse(http.Requests[5].Body).RootElement.GetProperty("expectedVersion").GetInt32().Should().Be(3);
        JsonDocument.Parse(http.Requests[3].Body).RootElement.GetProperty("privateKey").GetString().Should().Be("KEY");
    }

    /// <summary>A refusal is an UpstreamException with the code and status and no body URL or key.</summary>
    [Fact]
    public async Task A_refusal_is_an_UpstreamException_with_the_code_and_status_and_no_body_url_or_key()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Conflict,
            $"{{\"type\":\"SITE_SLUG_CONFLICT\",\"title\":\"Conflict\",\"status\":409,\"detail\":\"echo {Key} /home/secret\"}}");

        var act = () => api.CreateSiteAsync("bakery", "Bakery", "hp1:abc", CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<UpstreamException>()).Which;
        thrown.Code.Should().Be("SITE_SLUG_CONFLICT");
        thrown.Status.Should().Be(409);
        thrown.Message.Should().NotContain(Key).And.NotContain("/home").And.NotContain("sites-api").And.NotContain("echo");
    }

    /// <summary>A refusal without a JSON body has a code from the status.</summary>
    [Fact]
    public async Task A_refusal_without_a_json_body_has_a_code_from_the_status()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, "/api/v1/access/whoami", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("<html>gateway</html>"),
        }));

        var thrown = (await ((Func<Task>)(() => api.WhoAmIAsync(CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be("HTTP_502");
        thrown.Status.Should().Be(502);
    }

    /// <summary>A call that outlasts the timeout is an UpstreamException marked as a timeout.</summary>
    [Fact]
    public async Task A_call_that_outlasts_the_timeout_is_an_UpstreamException_marked_as_a_timeout()
    {
        var http = new FakeHttp();
        http.On(HttpMethod.Get, "/api/v1/access/whoami", async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return FakeHttp.Json(HttpStatusCode.OK, "{}");
        });
        var api = new SitesApi(http, new UpstreamEndpoint(new Uri("http://sites-api/"), Key, TimeSpan.FromMilliseconds(100)));

        var thrown = (await ((Func<Task>)(() => api.WhoAmIAsync(CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.IsTimeout.Should().BeTrue();
    }

    /// <summary>A JSON answer that declares more than the limit is refused as too large without being read.</summary>
    [Fact]
    public async Task A_json_answer_that_declares_more_than_the_limit_is_refused_as_too_large()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", HttpStatusCode.OK, new string(' ', UpstreamLimits.MaxResponseBytes + 1));

        var thrown = (await ((Func<Task>)(() => api.GetSiteAsync(SiteId, CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be(UpstreamErrorCodes.ResponseTooLarge);
    }

    /// <summary>A JSON answer with no declared length is stopped once it passes the limit.</summary>
    [Fact]
    public async Task A_json_answer_with_no_declared_length_is_stopped_once_it_passes_the_limit()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new UnknownLengthStream(new byte[UpstreamLimits.MaxResponseBytes + 1])),
        }));

        var thrown = (await ((Func<Task>)(() => api.GetSiteAsync(SiteId, CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be(UpstreamErrorCodes.ResponseTooLarge);
    }

    /// <summary>A refusal body over the error limit is not read and the code falls back to the status.</summary>
    [Fact]
    public async Task A_refusal_body_over_the_error_limit_falls_back_to_the_status_code()
    {
        var (api, http) = Create();
        var padding = new string('x', UpstreamLimits.MaxErrorBodyBytes);
        http.On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Conflict, $"{{\"type\":\"SITE_SLUG_EXISTS\",\"detail\":\"{padding}\"}}");

        var thrown = (await ((Func<Task>)(() => api.CreateSiteAsync("b", "B", "hp1:abc", CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be("HTTP_409");
        thrown.Status.Should().Be(409);
    }

    /// <summary>A call that must answer a body and answers none is a malformed response, not a null.</summary>
    [Fact]
    public async Task A_call_that_must_answer_a_body_and_answers_none_is_a_malformed_response()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", HttpStatusCode.NoContent);

        var thrown = (await ((Func<Task>)(() => api.GetSiteAsync(SiteId, CancellationToken.None))).Should().ThrowAsync<UpstreamException>()).Which;

        thrown.Code.Should().Be(UpstreamErrorCodes.MalformedResponse);
    }

    /// <summary>The prod target uses its own path segment.</summary>
    [Fact]
    public async Task The_prod_target_uses_its_own_path_segment()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/targets/prod", HttpStatusCode.NoContent);

        await api.SetTargetAsync(SiteId, SiteTarget.Prod, new TargetBody("h", 22, "u", "d.example.test", "KEY"), CancellationToken.None);

        http.Requests.Single().PathAndQuery.Should().Be($"/api/v1/sites/{SiteId}/targets/prod");
    }

    /// <summary>The target body never prints its key.</summary>
    [Fact]
    public void The_target_body_never_prints_its_key()
    {
        new TargetBody("h", 22, "u", "d.example.test", "PRIVATE-KEY").ToString().Should().NotContain("PRIVATE-KEY");
    }

    /// <summary>A stream that reports no length, as a chunked body does.</summary>
    /// <param name="data">The whole body the stream hands out.</param>
    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        /// <inheritdoc />
        public override bool CanSeek => false;
    }
}
