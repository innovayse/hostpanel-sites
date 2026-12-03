using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary><see cref="SitesApi"/>: the site service calls, their headers and bodies, and how a refusal surfaces.</summary>
public sealed class SitesApiTests
{
    /// <summary>The site service API key the client sends.</summary>
    private const string Key = "sk-SITES-SECRET";

    /// <summary>A site as the site service answers it, JSON.</summary>
    private const string SiteJson = """
        {"id":"0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d","slug":"bakery","displayName":"Bakery","ownerRef":"hp1:abc","status":"Active",
         "prod":{"host":"sites-host","port":22,"user":"st","domain":"st.example.test","hasKey":true,"keyFingerprint":"SHA256:x","previewDomain":"preview.st.example.test"},
         "lastVersionNumber":3,"liveStageRelease":"r3","liveProdRelease":null,
         "createdAt":"2026-10-31T10:00:00Z","updatedAt":"2026-10-31T10:00:00Z"}
        """;

    /// <summary>The id of the site in <see cref="SiteJson"/>.</summary>
    private static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The site service client over a fake upstream.</summary>
    /// <param name="baseUrl">The configured base URL, with or without a trailing slash.</param>
    /// <returns>The client and the upstream it calls.</returns>
    private static (SitesApi Api, FakeHttp Http) Create(string baseUrl = "https://sites.example.test/")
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
        request.Url.ToString().Should().Be("https://sites.example.test/api/v1/access/whoami");
        request.Headers["X-Api-Key"].Should().Be(Key);
        request.Headers.Should().NotContainKey("X-Service-Key");
        http.ClientNames.Should().Equal(SitesApi.ClientName);
    }

    /// <summary>Create posts camel case with the owner normalised.</summary>
    [Fact]
    public async Task Create_posts_camel_case_with_the_owner_normalised()
    {
        var (api, http) = Create("https://sites.example.test");
        http.On(HttpMethod.Post, "/api/v1/sites", HttpStatusCode.Created, SiteJson);

        var site = await api.CreateSiteAsync("bakery", "Bakery", " HP1:ABC ", CancellationToken.None);

        site.Id.Should().Be(SiteId);
        site.Prod!.Host.Should().Be("sites-host");
        site.Prod.PreviewDomain.Should().Be("preview.st.example.test");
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
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/targets/prod", HttpStatusCode.OK, SiteJson);
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/versions/3/publish", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"versionNumber\":3,\"status\":\"Running\"}");

        (await api.ListSitesAsync("HP1:abc", CancellationToken.None)).Should().ContainSingle();
        (await api.GetSiteAsync(SiteId, CancellationToken.None)).LastVersionNumber.Should().Be(3);
        var versions = await api.ListVersionsAsync(SiteId, 2, 10, CancellationToken.None);
        await api.SetTargetAsync(SiteId, new TargetBody("h", 22, "u", "d.example.test", "KEY", "preview.d.example.test"), CancellationToken.None);
        (await api.PublishAsync(SiteId, 3, CancellationToken.None)).VersionNumber.Should().Be(3);
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/stage/rollback", HttpStatusCode.Created, "{\"id\":\"9b2f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d\",\"versionNumber\":2,\"status\":\"Running\"}");
        await api.RollbackPreviewAsync(SiteId, 3, CancellationToken.None);

        versions.Items.Single().ReleaseId.Should().Be("r3");
        versions.TotalCount.Should().Be(11);
        http.Requests.Select(r => $"{r.Method} {r.PathAndQuery}").Should().Equal(
            "GET /api/v1/sites?ownerRef=hp1%3Aabc&pageNumber=1&pageSize=100",
            $"GET /api/v1/sites/{SiteId}",
            $"GET /api/v1/sites/{SiteId}/versions?pageNumber=2&pageSize=10",
            $"PUT /api/v1/sites/{SiteId}/targets/prod",
            $"POST /api/v1/sites/{SiteId}/versions/3/publish",
            $"POST /api/v1/sites/{SiteId}/stage/rollback");
        JsonDocument.Parse(http.Requests[5].Body).RootElement.GetProperty("expectedVersion").GetInt32().Should().Be(3);
        var target = JsonDocument.Parse(http.Requests[3].Body).RootElement;
        target.GetProperty("privateKey").GetString().Should().Be("KEY");
        target.GetProperty("previewDomain").GetString().Should().Be("preview.d.example.test");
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
        thrown.Message.Should().NotContain(Key).And.NotContain("/home").And.NotContain("sites.example.test").And.NotContain("echo");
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
        var api = new SitesApi(http, new UpstreamEndpoint(new Uri("https://sites.example.test/"), Key, TimeSpan.FromMilliseconds(100)));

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

    /// <summary>The hosting account is set on the one prod target, with the preview domain in the body.</summary>
    [Fact]
    public async Task The_hosting_account_is_set_on_the_prod_target()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/targets/prod", HttpStatusCode.NoContent);

        await api.SetTargetAsync(SiteId, new TargetBody("h", 22, "u", "d.example.test", "KEY", "preview.d.example.test"), CancellationToken.None);

        http.Requests.Single().PathAndQuery.Should().Be($"/api/v1/sites/{SiteId}/targets/prod");
    }

    /// <summary>The target body never prints its key.</summary>
    [Fact]
    public void The_target_body_never_prints_its_key()
    {
        new TargetBody("h", 22, "u", "d.example.test", "PRIVATE-KEY", "preview.d.example.test").ToString().Should().NotContain("PRIVATE-KEY");
    }

    /// <summary>Removing a version deletes that number on the site service's version route.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Removing_a_version_deletes_its_number()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Delete, $"/api/v1/sites/{SiteId}/versions/2", HttpStatusCode.NoContent);

        await api.RemoveVersionAsync(SiteId, 2, CancellationToken.None);

        var request = http.Requests.Single();
        request.Method.Should().Be(HttpMethod.Delete);
        request.PathAndQuery.Should().Be($"/api/v1/sites/{SiteId}/versions/2");
    }

    /// <summary>Each environment is prepared on its own path, with the database in the body.</summary>
    /// <param name="environment">The environment's name (the enum is internal).</param>
    /// <param name="segment">The path segment the site service routes on.</param>
    [Theory]
    [InlineData(nameof(SiteEnvironment.Preview), "stage")]
    [InlineData(nameof(SiteEnvironment.Prod), "prod")]
    public async Task Each_environment_is_prepared_on_its_own_path_with_the_database_in_the_body(string environment, string segment)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/{segment}/prepare", HttpStatusCode.NoContent);

        await api.PrepareAsync(SiteId, Enum.Parse<SiteEnvironment>(environment), new PrepareBody("db-host", 3306, "db", "dbu", "S3CRET", "/usr/bin/php8.3"), CancellationToken.None);

        var request = http.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.PathAndQuery.Should().Be($"/api/v1/sites/{SiteId}/{segment}/prepare");
        var body = JsonDocument.Parse(request.Body).RootElement;
        body.GetProperty("databaseHost").GetString().Should().Be("db-host");
        body.GetProperty("databasePort").GetInt32().Should().Be(3306);
        body.GetProperty("databaseName").GetString().Should().Be("db");
        body.GetProperty("databaseUser").GetString().Should().Be("dbu");
        body.GetProperty("databasePassword").GetString().Should().Be("S3CRET");
        body.GetProperty("phpCliPath").GetString().Should().Be("/usr/bin/php8.3");
    }

    /// <summary>The latest deployment of each environment is asked for by the segment the site service routes on, never by the enum name.</summary>
    /// <param name="environment">The environment's name (the enum is internal).</param>
    /// <param name="segment">The query value the site service accepts.</param>
    [Theory]
    [InlineData(nameof(SiteEnvironment.Preview), "stage")]
    [InlineData(nameof(SiteEnvironment.Prod), "prod")]
    public async Task The_latest_deployment_is_asked_for_by_the_environment_segment(string environment, string segment)
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}/deployments", HttpStatusCode.OK, """{"items":[],"totalCount":0,"pageNumber":1,"pageSize":1}""");

        var latest = await api.LatestDeploymentAsync(SiteId, Enum.Parse<SiteEnvironment>(environment), CancellationToken.None);

        latest.Should().BeNull();
        http.Requests.Single().PathAndQuery.Should().Be($"/api/v1/sites/{SiteId}/deployments?environment={segment}&pageNumber=1&pageSize=1");
    }

    /// <summary>The prepare body never prints its password.</summary>
    [Fact]
    public void The_prepare_body_never_prints_its_password()
    {
        new PrepareBody("db-host", 3306, "db", "dbu", "S3CRET", "/usr/bin/php8.3").ToString().Should().NotContain("S3CRET");
    }

    /// <summary>The preview link is issued by a POST without a body and read as an address and an expiry.</summary>
    [Fact]
    public async Task The_preview_link_is_issued_by_a_post_without_a_body()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Post, $"/api/v1/sites/{SiteId}/preview-link", HttpStatusCode.OK, "{\"url\":\"https://preview.st.example.test/?t=abc\",\"expiresAt\":\"2026-11-19T10:00:00Z\"}");

        var link = await api.IssuePreviewLinkAsync(SiteId, CancellationToken.None);

        link.Url.Should().Be("https://preview.st.example.test/?t=abc");
        link.ExpiresAt.Should().Be(DateTimeOffset.Parse("2026-11-19T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        http.Requests.Single().Method.Should().Be(HttpMethod.Post);
        http.Requests.Single().Body.Should().BeEmpty();
    }

    /// <summary>A preview link never prints its address, whose token is a credential.</summary>
    [Fact]
    public void A_preview_link_never_prints_its_address()
    {
        new PreviewLinkInfo("https://preview.st.example.test/?t=SECRET-TOKEN", DateTimeOffset.UnixEpoch).ToString().Should().NotContain("SECRET-TOKEN");
    }


    /// <summary>The frame origin is a PUT to the site's preview-frame-origin route with the origin alone in the body.</summary>
    [Fact]
    public async Task The_frame_origin_is_put_with_the_origin_alone()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/preview-frame-origin", HttpStatusCode.NoContent);

        await api.SetPreviewFrameOriginAsync(SiteId, "https://portal.example.test", CancellationToken.None);

        var request = http.Requests.Single();
        request.Method.Should().Be(HttpMethod.Put);
        request.Url.ToString().Should().Be($"https://sites.example.test/api/v1/sites/{SiteId}/preview-frame-origin");
        request.Headers["X-Api-Key"].Should().Be(Key);
        request.Body.Should().Be("{\"origin\":\"https://portal.example.test\"}");
    }

    /// <summary>A refused frame origin surfaces as the plugin's own exception, with the status and no service text.</summary>
    [Fact]
    public async Task A_refused_frame_origin_is_an_upstream_exception()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Put, $"/api/v1/sites/{SiteId}/preview-frame-origin", HttpStatusCode.BadRequest, "{\"type\":\"BAD\",\"detail\":\"/srv/secret\"}");

        var act = () => api.SetPreviewFrameOriginAsync(SiteId, "https://portal.example.test", CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<UpstreamException>()).Which;
        thrown.Status.Should().Be(400);
        thrown.Message.Should().NotContain("/srv/secret");
    }

    /// <summary>The site's frame origin is read, and is null when the site service does not write it.</summary>
    [Fact]
    public async Task The_frame_origin_of_a_site_is_read()
    {
        var (api, http) = Create();
        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", HttpStatusCode.OK,
            SiteJson.Replace("\"liveProdRelease\":null", "\"liveProdRelease\":null,\"previewFrameOrigin\":\"https://portal.example.test\"", StringComparison.Ordinal));

        (await api.GetSiteAsync(SiteId, CancellationToken.None)).PreviewFrameOrigin.Should().Be("https://portal.example.test");

        http.On(HttpMethod.Get, $"/api/v1/sites/{SiteId}", HttpStatusCode.OK, SiteJson);
        (await api.GetSiteAsync(SiteId, CancellationToken.None)).PreviewFrameOrigin.Should().BeNull();
    }
    /// <summary>A stream that reports no length, as a chunked body does.</summary>
    /// <param name="data">The whole body the stream hands out.</param>
    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        /// <inheritdoc />
        public override bool CanSeek => false;
    }
}
