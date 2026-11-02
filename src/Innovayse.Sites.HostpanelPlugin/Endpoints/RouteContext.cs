using System.Globalization;
using System.Net;
using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Owners;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Microsoft.Extensions.Logging;

namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>
/// What every client route of a service needs, read once: the verified service id, the caller's owner, the plugin's
/// records, the caller's services, and replies in the caller's language.
/// </summary>
internal sealed class RouteContext
{
    /// <summary>The largest body a route reads; the host allows more, the plugin needs far less.</summary>
    public const int MaxBodyBytes = 64 * 1024;

    /// <summary>JSON of replies: camelCase.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Initializes a new instance of the <see cref="RouteContext"/> class.</summary>
    /// <param name="call">The call.</param>
    /// <param name="serviceId">The verified service.</param>
    /// <param name="owner">The caller's owner.</param>
    /// <param name="links">The plugin's records.</param>
    /// <param name="services">The caller's services.</param>
    private RouteContext(PluginCall call, int serviceId, string owner, SiteLinks links, ServiceSnapshot services)
    {
        Call = call;
        ServiceId = serviceId;
        Owner = owner;
        Links = links;
        Services = services;
    }

    /// <summary>Gets the call.</summary>
    public PluginCall Call { get; }

    /// <summary>Gets the verified service id.</summary>
    public int ServiceId { get; }

    /// <summary>Gets the caller's owner reference.</summary>
    public string Owner { get; }

    /// <summary>Gets the plugin's records of the caller.</summary>
    public SiteLinks Links { get; }

    /// <summary>Gets the caller's services.</summary>
    public ServiceSnapshot Services { get; }

    /// <summary>Gets the call's language.</summary>
    public string Language => Call.Language;

    /// <summary>
    /// Reads the context, or the reply that ends the call: a service id that is not a positive integer, a caller without
    /// a client, or a service that is not live hosting all answer not found, alike.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The context, or the reply.</returns>
    public static async Task<(RouteContext? Context, PluginReply? Reply)> ReadAsync(
        PluginCall call, PluginSettings settings, ILogger logger, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!call.RouteValues.TryGetValue("serviceId", out var raw)
            || !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var serviceId)
            || serviceId <= 0
            || string.IsNullOrWhiteSpace(call.Caller.ClientRef))
        {
            return (null, Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var services = await new ServiceRoles(settings).ReadAsync(call.Host, serviceId, ct);
        if (services.Prod is null)
        {
            return (null, Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var owner = OwnerRef.FromClientRef(settings.OwnerPrefix, call.Caller.ClientRef);
        return (new RouteContext(call, serviceId, owner, new SiteLinks(call.Store, logger), services), null);
    }

    /// <summary>A problem reply with a sentence.</summary>
    /// <param name="language">The language.</param>
    /// <param name="status">The status.</param>
    /// <param name="text">The sentence key.</param>
    /// <param name="args">Its values.</param>
    /// <returns>The reply.</returns>
    public static PluginReply Problem(string language, HttpStatusCode status, string text, params object[] args) =>
        new PluginProblemReply((int)status, Texts.Get(text, language, args));

    /// <summary>A problem reply in the call's language.</summary>
    /// <param name="status">The status.</param>
    /// <param name="text">The sentence key.</param>
    /// <param name="args">Its values.</param>
    /// <returns>The reply.</returns>
    public PluginReply Problem(HttpStatusCode status, string text, params object[] args) => Problem(Language, status, text, args);

    /// <summary>A JSON reply.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The reply.</returns>
    public static PluginReply Ok(object value) => new PluginJsonReply(JsonSerializer.SerializeToElement(value, value.GetType(), Json));

    /// <summary>Reads the body as a JSON object, refusing one over 64 KB or not an object.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The object, or null when it is too large or not an object.</returns>
    public async Task<JsonElement?> BodyAsync(CancellationToken ct)
    {
        var buffer = new byte[MaxBodyBytes + 1];
        var read = 0;
        int n;
        while (read < buffer.Length && (n = await Call.Body.ReadAsync(buffer.AsMemory(read), ct)) > 0)
        {
            read += n;
        }

        if (read > MaxBodyBytes)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(buffer.AsMemory(0, read));
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
