using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// What every route of a service needs, read once: the verified service id, the caller's owner, the plugin's
/// records, the caller's services, and replies in the caller's language.
/// </summary>
internal sealed class RouteContext
{
    /// <summary>The largest body a route reads; the host allows more, the plugin needs far less.</summary>
    public const int MaxBodyBytes = 64 * 1024;

    /// <summary>The name of the service in a route and in the query the host resolves an admin call's client from.</summary>
    private const string ServiceIdMember = "serviceId";

    /// <summary>The body member naming the version an action's caller saw.</summary>
    private const string ExpectedVersionMember = "expectedVersion";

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
    /// Reads the context of a client call, or the reply that ends it: a service id that is not a positive integer, a caller
    /// without a client, or a service the host does not list for the caller all answer not found, alike. A service of the
    /// caller that holds no site and that the host does not bind to the plugin ends a read as <see cref="RouteRead.Outside"/>.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The context, or the reply.</returns>
    public static async Task<RouteRead> ReadAsync(
        PluginCall call, PluginSettings settings, ILogger logger, CancellationToken ct)
    {
        if (ServiceIdOf(call) is not { } serviceId || string.IsNullOrWhiteSpace(call.Caller.ClientRef))
        {
            return RouteRead.Ended(Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var services = await new ServiceRoles(settings).ReadAsync(call.Host, serviceId, ct);
        if (services.Prod is null)
        {
            return RouteRead.Ended(Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var links = new SiteLinks(call.Store, logger);

        // A read of a service with a record is one the plugin built on; any other read is of one only when the host binds its
        // product. A write is never gated here: creating a site asks the host itself and answers its reason in a sentence.
        if (call.Method == PluginRouteMethod.Get
            && await links.SiteAsync(serviceId, ct) is null
            && !await SiteServiceBinding.IsBoundAsync(call.Host, serviceId, ct))
        {
            return RouteRead.Outside(Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var owner = OwnerRef.FromClientRef(settings.OwnerPrefix, call.Caller.ClientRef);
        return RouteRead.Verified(new RouteContext(call, serviceId, owner, links, services));
    }

    /// <summary>
    /// Reads the context of an admin call about one service, or the reply that ends it. The host binds the call to the
    /// service's client from the service named in the query (<c>serviceId</c>) and gives the plugin that client's reference
    /// and store, but lists nothing of the account; so the route's service is accepted only when it is the one the host
    /// resolved, and a call the host bound to no client (a service it does not know) answers not found.
    /// </summary>
    /// <param name="call">The admin call.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="logger">Logger.</param>
    /// <returns>The context, or the reply.</returns>
    public static RouteRead ReadAdmin(PluginCall call, PluginSettings settings, ILogger logger)
    {
        if (ServiceIdOf(call) is not { } serviceId
            || string.IsNullOrWhiteSpace(call.Caller.ClientRef)
            || !call.Query.TryGetValue(ServiceIdMember, out var named)
            || named.Count != 1
            || named[0] != call.RouteValues[ServiceIdMember])
        {
            return RouteRead.Ended(Problem(call.Language, HttpStatusCode.NotFound, "site.notFound"));
        }

        var owner = OwnerRef.FromClientRef(settings.OwnerPrefix, call.Caller.ClientRef);
        return RouteRead.Verified(new RouteContext(call, serviceId, owner, new SiteLinks(call.Store, logger), ServiceSnapshot.Unlisted));
    }

    /// <summary>The service a route names.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The service id, or null when the route names none or one that is not a positive whole number.</returns>
    private static int? ServiceIdOf(PluginCall call) =>
        call.RouteValues.TryGetValue(ServiceIdMember, out var raw)
        && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var serviceId)
        && serviceId > 0
            ? serviceId
            : null;

    /// <summary>
    /// A problem reply: the sentence key as the stable machine code in snake_case (<c>create.noHosting</c> is
    /// <c>create_no_hosting</c>) and the sentence in the caller's language as the detail.
    /// </summary>
    /// <param name="language">The language.</param>
    /// <param name="status">The status.</param>
    /// <param name="text">The sentence key.</param>
    /// <param name="args">Its values.</param>
    /// <returns>The reply.</returns>
    public static PluginReply Problem(string language, HttpStatusCode status, string text, params object[] args) =>
        PluginReply.Problem((int)status, ProblemCode(text), Texts.Get(text, language, args));

    /// <summary>The machine code of a sentence key: its parts joined by <c>_</c>, each camelCase word lowercased and split by <c>_</c>.</summary>
    /// <param name="text">The sentence key, such as <c>site.notFound</c>.</param>
    /// <returns>The code, such as <c>site_not_found</c>.</returns>
    public static string ProblemCode(string text)
    {
        var code = new StringBuilder(text.Length + 8);
        foreach (var character in text)
        {
            if (character == '.')
            {
                code.Append('_');
            }
            else if (char.IsAsciiLetterUpper(character))
            {
                code.Append('_').Append(char.ToLowerInvariant(character));
            }
            else
            {
                code.Append(character);
            }
        }

        return code.ToString();
    }

    /// <summary>A problem reply in the call's language.</summary>
    /// <param name="status">The status.</param>
    /// <param name="text">The sentence key.</param>
    /// <param name="args">Its values.</param>
    /// <returns>The reply.</returns>
    public PluginReply Problem(HttpStatusCode status, string text, params object[] args) => Problem(Language, status, text, args);

    /// <summary>A JSON reply; the host serialises the value as camelCase JSON.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The reply.</returns>
    public static PluginReply Ok(object value) => PluginReply.Json(value);

    /// <summary>The version the page showed when the caller clicked, which an action sends back to say what it saw.</summary>
    /// <returns>The number, or null when the body names no whole number from 1 up.</returns>
    public int? ExpectedVersion() =>
        Body() is { } body
        && body.TryGetProperty(ExpectedVersionMember, out var member)
        && member.ValueKind == JsonValueKind.Number
        && member.TryGetInt32(out var number)
        && number >= 1
            ? number
            : null;

    /// <summary>The version number a form sends under <c>number</c>, as a JSON number or the digits of a text field.</summary>
    /// <returns>The number, or null when the body names no whole number from 1 up.</returns>
    public int? VersionNumber()
    {
        if (Body() is not { } body || !body.TryGetProperty("number", out var member))
        {
            return null;
        }

        var number = member.ValueKind switch
        {
            JsonValueKind.Number when member.TryGetInt32(out var value) => value,
            JsonValueKind.String when int.TryParse(member.GetString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value) => value,
            _ => 0,
        };
        return number >= 1 ? number : null;
    }

    /// <summary>Reads the body as a JSON object, refusing one over 64 KB, not sent as JSON, not JSON, or not an object.</summary>
    /// <returns>The object, or null when it is refused.</returns>
    public JsonElement? Body() => Body(MaxBodyBytes);

    /// <summary>Reads the body as a JSON object, refusing one over a limit, not sent as JSON, not JSON, or not an object.</summary>
    /// <param name="maxBytes">The largest body read, for a route that takes more than text (a voice clip).</param>
    /// <returns>The object, or null when it is refused.</returns>
    public JsonElement? Body(int maxBytes)
    {
        var body = Call.Body;
        if (body.Length > maxBytes
            || !MediaTypeHeaderValue.TryParse(Call.ContentType, out var mediaType)
            || !string.Equals(mediaType.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
