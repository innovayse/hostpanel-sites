using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>
/// One client's world for route tests: its services (live 10 on product 4, another 12 on product 6), its store, the fake upstreams, a capturing logger, and calls of the plugin as the host makes them.
/// </summary>
public sealed class Calls
{
    /// <summary>The live hosting service.</summary>
    public const int Prod = 10;

    /// <summary>The site the site service creates.</summary>
    public static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The preview domain of the site: a subdomain of the live service's domain.</summary>
    public const string PreviewDomain = "preview.bakery.example.test";

    /// <summary>The plugin-scoped client reference of the test client.</summary>
    public const string TestClientRef = "Zq-8_client-ref";

    /// <summary>The owner's panel key; invented.</summary>
    public const string PanelKey = "aik_PANELLSECRET0123456789abcdefghijklmnopqrs-_";

    /// <summary>The test client's owner reference under the <c>hp1</c> prefix.</summary>
    public static string TestOwner => OwnerRef.FromClientRef("hp1", TestClientRef);

    /// <summary>The data protection the plugins of this world share, as one host's plugins share its key ring.</summary>
    public EphemeralDataProtectionProvider Protection { get; } = new();

    /// <summary>The host API of a client call: the services of this client.</summary>
    public FakeHostApi Host { get; } = new FakeHostApi().With(Prod, 4, domain: "bakery.example.test").With(12, 6).WithoutBinding(12);

    /// <summary>Whether the host of a client call offers the hosting capability; false makes it an older host with the base API only.</summary>
    public bool HostOffersHosting { get; set; } = true;

    /// <summary>The client-scoped store a client call gets.</summary>
    public FakeStore Store { get; } = new();

    /// <summary>The plugin-wide store an admin call gets: the host binds no client to it.</summary>
    public FakeStore AdminStore { get; } = new();

    /// <summary>Whether the host binds an admin call about a service to that service's client (it does when it knows the service).</summary>
    public bool AdminBindsClient { get; set; } = true;

    /// <summary>The host API of an admin call: it lists nothing of the client.</summary>
    public FakeHostApi AdminHost { get; } = new();

    /// <summary>A host to give admin calls instead of <see cref="AdminHost"/>, or null.</summary>
    public IPluginHostApi? AdminHostOverride { get; set; }

    /// <summary>
    /// The fake upstreams, the site service and the AI service. Ending the site's edit scope, which every message without a
    /// selection does first, answers 204 unless a test says otherwise.
    /// </summary>
    public FakeHttp Http { get; } = new FakeHttp().On(HttpMethod.Delete, $"/api/v1/sites/{SiteId}/edit-scope", HttpStatusCode.NoContent);

    /// <summary>Every line the plugin logged, for leak checks.</summary>
    public CapturingLogger Logs { get; } = new();

    /// <summary>The plugin's settings as configuration keys and values; a test may change them before building the plugin.</summary>
    public Dictionary<string, string?> Settings { get; } = PluginSettingsTests.Valid();

    /// <summary>The clock the plugin reads.</summary>
    public TimeProvider Time { get; set; } = TimeProvider.System;

    /// <summary>The plugin-scoped client reference the host binds to a client call; empty means no client.</summary>
    public string ClientRef { get; set; } = TestClientRef;

    /// <summary>This client's owner reference, as the plugin derives it from the client reference.</summary>
    public string Owner => TestOwner;

    /// <summary>The site as the site service answers it.</summary>
    /// <param name="livePreview">The release live on the preview, or null.</param>
    /// <param name="owner">The owner, or this client's.</param>
    /// <param name="liveProd">The release live on the live site, or null.</param>
    /// <returns>The JSON.</returns>
    public string SiteJson(string? livePreview = "r3", string? owner = null, string? liveProd = null) => $$"""
        {"id":"{{SiteId}}","slug":"bakery","displayName":"Bakery","ownerRef":"{{owner ?? Owner}}","status":"Active",
         "prod":{"host":"sites-host","port":22,"user":"u10","domain":"bakery.example.test","hasKey":true,"keyFingerprint":"SHA256:y","previewDomain":"preview.bakery.example.test"},
         "lastVersionNumber":3,"liveStageRelease":{{(livePreview is null ? "null" : $"\"{livePreview}\"")}},"liveProdRelease":{{(liveProd is null ? "null" : $"\"{liveProd}\"")}},
         "createdAt":"2026-10-31T10:00:00Z","updatedAt":"2026-10-31T10:00:00Z"}
        """;

    /// <summary>The plugin, built as the host builds it.</summary>
    /// <returns>The plugin.</returns>
    public SitesPlugin Plugin() => new(PluginSettingsTests.Config(Settings), Http, Logs.For<SitesPlugin>(), Time, Protection, AdminStore);

    /// <summary>Stores <see cref="PanelKey"/> as the owner's connected AI account, encrypted as the plugin stores it.</summary>
    /// <param name="prefix">The owner reference prefix the server gave.</param>
    /// <returns>This world.</returns>
    public Calls Connect(string prefix = "hp1")
    {
        var protector = new DataProtectionPanelSecretProtector(Protection);
        new PanelStore(AdminStore, protector, prefix, NullLogger.Instance)
            .SaveConnectionAsync(protector.Protect(PanelKey), prefix, "Acme Hosting", CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return this;
    }

    /// <summary>Calls a route on the live service.</summary>
    /// <param name="route">The route.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="serviceId">The route's service id.</param>
    /// <param name="language">The language.</param>
    /// <param name="query">The query.</param>
    /// <returns>The reply.</returns>
    public Task<PluginReply> ClientAsync(HostRoute route, object? body = null, string serviceId = "10", string language = "en", Dictionary<string, IReadOnlyList<string>>? query = null) =>
        Plugin().HandleAsync(Call(route, body, serviceId, language, query), CancellationToken.None);

    /// <summary>
    /// A call as the host (hostpanel PR 791) builds it: a client call carries the client and its store and services, an
    /// admin call no client, a plugin-wide store and a host bound to no client. A body is sent as JSON unless another
    /// media type is named.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="serviceId">The route's service id, or null for none.</param>
    /// <param name="language">The language.</param>
    /// <param name="query">The query.</param>
    /// <param name="contentType">The media type of a body.</param>
    /// <returns>The call.</returns>
    public PluginCall Call(
        HostRoute route, object? body, string? serviceId, string language = "en", Dictionary<string, IReadOnlyList<string>>? query = null, string contentType = "application/json")
    {
        var values = new Dictionary<string, string>();
        if (serviceId is not null)
        {
            values["serviceId"] = serviceId;
        }

        var bytes = body switch
        {
            null => [],
            string raw => Encoding.UTF8.GetBytes(raw),
            _ => JsonSerializer.SerializeToUtf8Bytes(body),
        };
        var admin = route.Area == PluginArea.Admin;

        // The host resolves the client of an admin call from the service named in the query, and binds the call to it.
        var aboutClient = admin && AdminBindsClient && serviceId is not null;
        return new PluginCall
        {
            Area = route.Area,
            Method = route.Method,
            Route = route.Template,
            Language = language,
            Caller = new PluginCaller { ClientRef = !admin || aboutClient ? ClientRef : null, UserRef = "user-ref" },
            Host = admin ? AdminHostOverride ?? AdminHost : ClientHost(),
            Store = admin && !aboutClient ? AdminStore : Store,
            RouteValues = values,
            Query = query ?? (aboutClient ? new Dictionary<string, IReadOnlyList<string>> { ["serviceId"] = [serviceId!] } : []),
            Body = bytes,
            ContentType = body is null ? null : contentType,
        };
    }

    /// <summary>The host API a client call gets: the fake itself, or a host that offers the base API only.</summary>
    /// <returns>The host API.</returns>
    private IPluginHostApi ClientHost()
    {
        if (HostOffersHosting)
        {
            return Host;
        }

        return new PlainHostApi(Host);
    }

    /// <summary>The JSON of a reply, serialised as the host serialises it.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement Json(PluginReply reply)
    {
        reply.Kind.Should().Be(PluginReplyKind.Json);
        return JsonSerializer.SerializeToElement(reply.Body, HostJson);
    }

    /// <summary>The problem of a reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <param name="status">The status expected.</param>
    /// <returns>The sentence.</returns>
    public static string Problem(PluginReply reply, HttpStatusCode status)
    {
        reply.Kind.Should().Be(PluginReplyKind.Problem);
        reply.Status.Should().Be((int)status);
        reply.Code.Should().MatchRegex("^[a-z]+(_[a-z]+)*$");
        return reply.Detail!;
    }

    /// <summary>How the host serialises a JSON reply: camelCase.</summary>
    private static readonly JsonSerializerOptions HostJson = new(JsonSerializerDefaults.Web);
}
