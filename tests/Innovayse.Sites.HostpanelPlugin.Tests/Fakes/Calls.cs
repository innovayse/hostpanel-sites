using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;
using Microsoft.Extensions.Logging;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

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

    public FakeHostApi Host { get; } = new FakeHostApi().With(Prod, 4, domain: "bakery.example.test").With(Stage, 5, domain: "stage-bakery.example.test").With(12, 6);

    public FakeStore Store { get; } = new();

    public FakeHttp Http { get; } = new();

    public CapturingLogger Logs { get; } = new();

    public Dictionary<string, string?> Settings { get; } = PluginSettingsTests.Valid();

    public string ClientRef { get; set; } = FulfilmentTestData.ClientRef;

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

    /// <summary>Calls a client route of the live service.</summary>
    /// <param name="routeId">The route.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="serviceId">The route's service id.</param>
    /// <param name="language">The language.</param>
    /// <param name="query">The query.</param>
    /// <returns>The reply.</returns>
    public Task<PluginReply> ClientAsync(string routeId, object? body = null, string serviceId = "10", string language = "en", Dictionary<string, string>? query = null) =>
        Plugin().HandleAsync(Call(routeId, PluginArea.Client, body, serviceId, language, query), CancellationToken.None);

    /// <summary>A call as the host builds it.</summary>
    /// <param name="routeId">The route.</param>
    /// <param name="area">The area.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="serviceId">The route's service id, or null for none.</param>
    /// <param name="language">The language.</param>
    /// <param name="query">The query.</param>
    /// <returns>The call.</returns>
    public PluginCall Call(string routeId, PluginArea area, object? body, string? serviceId, string language = "en", Dictionary<string, string>? query = null)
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
        return new PluginCall(
            routeId, values, query ?? [], new MemoryStream(bytes), language,
            new PluginCaller(area, ClientRef, null, new HashSet<string>(), "user-ref"), Host, Store);
    }

    /// <summary>The JSON of a reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement Json(PluginReply reply) => reply.Should().BeOfType<PluginJsonReply>().Subject.Body;

    /// <summary>The problem of a reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <param name="status">The status expected.</param>
    /// <returns>The sentence.</returns>
    public static string Problem(PluginReply reply, HttpStatusCode status)
    {
        var problem = reply.Should().BeOfType<PluginProblemReply>().Subject;
        problem.Status.Should().Be((int)status);
        return problem.Detail;
    }
}

/// <summary>A logger that keeps every line it was given, formatted, for leak checks.</summary>
public sealed class CapturingLogger
{
    public List<string> Lines { get; } = [];

    public ILogger<T> For<T>() => new Logger<T>(this);

    private sealed class Logger<T>(CapturingLogger owner) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            owner.Lines.Add($"{formatter(state, exception)} {exception}");
        }
    }
}
