using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Settings;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fakes;

/// <summary>
/// One client's world for route tests: its services (live 10 on product 4, stage 13 on product 5, credits 12 on
/// product 6), its store, the fake upstreams, a capturing logger, and calls of the plugin as the host makes them.
/// </summary>
public sealed class Calls
{
    /// <summary>The live hosting service.</summary>
    public const int Prod = 10;

    /// <summary>The stage service.</summary>
    public const int Stage = 13;

    /// <summary>The site innovayse-sites creates.</summary>
    public static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The host API of a client call: the live, stage and credits services of this client.</summary>
    public FakeHostApi Host { get; } = new FakeHostApi().With(Prod, 4, domain: "bakery.example.test").With(Stage, 5, domain: "stage-bakery.example.test").With(12, 6);

    /// <summary>The client-scoped store a client call gets.</summary>
    public FakeStore Store { get; } = new();

    /// <summary>The plugin-wide store an admin call gets: the host binds no client to it.</summary>
    public FakeStore AdminStore { get; } = new();

    /// <summary>The host API of an admin call: bound to no client, so it lists nothing.</summary>
    public FakeHostApi AdminHost { get; } = new();

    /// <summary>The fake upstreams, innovayse-sites and innovayse-ai.</summary>
    public FakeHttp Http { get; } = new();

    /// <summary>Every line the plugin logged, for leak checks.</summary>
    public CapturingLogger Logs { get; } = new();

    /// <summary>The plugin's settings as configuration keys and values; a test may change them before building the plugin.</summary>
    public Dictionary<string, string?> Settings { get; } = PluginSettingsTests.Valid();

    /// <summary>The plugin-scoped client reference the host binds to a client call; empty means no client.</summary>
    public string ClientRef { get; set; } = FulfilmentTestData.ClientRef;

    /// <summary>This client's owner reference, as the plugin derives it from the client reference.</summary>
    public string Owner => FulfilmentTestData.Owner;

    /// <summary>The site as innovayse-sites answers it.</summary>
    /// <param name="liveStage">The release live on stage, or null.</param>
    /// <param name="owner">The owner, or this client's.</param>
    /// <returns>The JSON.</returns>
    public string SiteJson(string? liveStage = "r3", string? owner = null) => $$"""
        {"id":"{{SiteId}}","slug":"bakery","displayName":"Bakery","ownerRef":"{{owner ?? Owner}}","status":"Active",
         "stage":{"host":"sites-host","port":22,"user":"u13","domain":"stage-bakery.example.test","hasKey":true,"keyFingerprint":"SHA256:x"},
         "prod":{"host":"sites-host","port":22,"user":"u10","domain":"bakery.example.test","hasKey":true,"keyFingerprint":"SHA256:y"},
         "lastVersionNumber":3,"liveStageRelease":{{(liveStage is null ? "null" : $"\"{liveStage}\"")}},"liveProdRelease":null,
         "createdAt":"2026-10-31T10:00:00Z","updatedAt":"2026-10-31T10:00:00Z"}
        """;

    /// <summary>The plugin, built as the host builds it.</summary>
    /// <returns>The plugin.</returns>
    public SitesPlugin Plugin() => new(PluginSettingsTests.Config(Settings), Http, Logs.For<SitesPlugin>(), TimeProvider.System);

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
        return new PluginCall
        {
            Area = route.Area,
            Method = route.Method,
            Route = route.Template,
            Language = language,
            Caller = new PluginCaller { ClientRef = admin ? null : ClientRef, UserRef = "user-ref" },
            Host = admin ? AdminHost : Host,
            Store = admin ? AdminStore : Store,
            RouteValues = values,
            Query = query ?? [],
            Body = bytes,
            ContentType = body is null ? null : contentType,
        };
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

/// <summary>A logger that keeps every line it was given, formatted, for leak checks.</summary>
public sealed class CapturingLogger
{
    /// <summary>Every formatted line logged, with its exception, in order.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>A logger for one category that writes into this capture.</summary>
    /// <typeparam name="T">The category the logger is for.</typeparam>
    /// <returns>The logger.</returns>
    public ILogger<T> For<T>() => new Logger<T>(this);

    /// <summary>A logger for one category that writes every formatted line into its capture.</summary>
    /// <typeparam name="T">The category the logger is for.</typeparam>
    /// <param name="owner">The capture every line is added to.</param>
    private sealed class Logger<T>(CapturingLogger owner) : ILogger<T>
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            owner.Lines.Add($"{formatter(state, exception)} {exception}");
        }
    }
}
