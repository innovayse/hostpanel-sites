using System.Globalization;
using System.Net;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The device flow routes (<c>/v1/panel-connect</c>) and the panel routes (<c>/v1/key/panel</c>) of the AI service. The
/// plugin has no key of its own for the service: the panel routes are called with the owner's panel key (<c>X-AI-Key</c>).
/// </summary>
internal sealed class PanelApi : UpstreamClient, IPanelApi
{
    /// <summary>The header the panel key goes in.</summary>
    private const string AiKeyHeader = "X-AI-Key";

    /// <summary>The route that opens a device session.</summary>
    private const string SessionsRoute = "v1/panel-connect/sessions";

    /// <summary>The route a device session is polled on.</summary>
    private const string TokenRoute = "v1/panel-connect/token";

    /// <summary>The owner's account; the clients are below it.</summary>
    private const string PanelRoute = "v1/key/panel";

    /// <summary>Initializes a new instance of the <see cref="PanelApi"/> class.</summary>
    /// <param name="clients">Creates the named client.</param>
    /// <param name="endpoint">The AI service: its address and the call time limit; it has no key of the plugin's.</param>
    public PanelApi(IHttpClientFactory clients, UpstreamEndpoint endpoint)
        : base(clients, endpoint)
    {
    }

    /// <inheritdoc />
    protected override string Name => AiSitesApi.ClientName;

    /// <inheritdoc />
    protected override string KeyHeader => AiKeyHeader;

    /// <inheritdoc />
    public Task<DeviceSession> StartSessionAsync(string panelName, string panelUrl, string? previousPrefix, CancellationToken ct) =>
        SendForAsync<DeviceSession>(HttpMethod.Post, SessionsRoute, new SessionBody(panelName, panelUrl, previousPrefix), ct);

    /// <inheritdoc />
    public Task<DeviceToken> PollAsync(string deviceCode, CancellationToken ct) =>
        SendForAsync<DeviceToken>(HttpMethod.Post, TokenRoute, new TokenBody(deviceCode), ct);

    /// <inheritdoc />
    public Task<PanelAccount> AccountAsync(AiApiKey key, CancellationToken ct) =>
        SendForAsync<PanelAccount>(HttpMethod.Get, PanelRoute, null, ct, key.Value);

    /// <inheritdoc />
    public Task<PanelClientPage> ClientsAsync(AiApiKey key, int page, int pageSize, CancellationToken ct) =>
        SendForAsync<PanelClientPage>(
            HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"{PanelRoute}/clients?page={page}&pageSize={pageSize}"),
            null,
            ct,
            key.Value);

    /// <inheritdoc />
    public Task<PanelClient> ClientAsync(AiApiKey key, string ownerRef, CancellationToken ct) =>
        SendForAsync<PanelClient>(HttpMethod.Get, ClientPath(ownerRef), null, ct, key.Value);

    /// <inheritdoc />
    public Task GrantAsync(AiApiKey key, string ownerRef, string reference, int credits, string kind, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, $"{ClientPath(ownerRef)}/grants", new GrantBody(reference, credits, kind), ct, key.Value);

    /// <inheritdoc />
    public async Task<PanelGrant?> FindGrantAsync(AiApiKey key, string ownerRef, string reference, CancellationToken ct)
    {
        try
        {
            return await SendForAsync<PanelGrant>(HttpMethod.Get, GrantPath(ownerRef, reference), null, ct, key.Value);
        }
        catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Task<PanelRefund> RefundGrantAsync(AiApiKey key, string ownerRef, string reference, int credits, CancellationToken ct) =>
        SendForAsync<PanelRefund>(HttpMethod.Post, $"{GrantPath(ownerRef, reference)}/refund", new RefundBody(credits), ct, key.Value);

    /// <summary>The path of one client.</summary>
    /// <param name="ownerRef">The owner reference, normalised before it is sent.</param>
    /// <returns>The path.</returns>
    private static string ClientPath(string ownerRef) => $"{PanelRoute}/clients/{Uri.EscapeDataString(OwnerRef.Normalize(ownerRef))}";

    /// <summary>The path of one grant of a client.</summary>
    /// <param name="ownerRef">The owner reference.</param>
    /// <param name="reference">The grant's reference.</param>
    /// <returns>The path.</returns>
    private static string GrantPath(string ownerRef, string reference) => $"{ClientPath(ownerRef)}/grants/{Uri.EscapeDataString(reference)}";

    /// <summary>The body that opens a device session.</summary>
    /// <param name="PanelName">The panel's name.</param>
    /// <param name="PanelUrl">The panel's address.</param>
    /// <param name="PreviousPrefix">The prefix already in use; not sent when there is none.</param>
    private sealed record SessionBody(string PanelName, string PanelUrl, string? PreviousPrefix);

    /// <summary>The body of a poll.</summary>
    /// <param name="DeviceCode">The session's secret.</param>
    private sealed record TokenBody(string DeviceCode);

    /// <summary>The body of a grant.</summary>
    /// <param name="Reference">The reference.</param>
    /// <param name="Credits">The credits.</param>
    /// <param name="Kind">The kind.</param>
    private sealed record GrantBody(string Reference, int Credits, string Kind);

    /// <summary>The body of a refund.</summary>
    /// <param name="Credits">The cumulative target.</param>
    private sealed record RefundBody(int Credits);
}
