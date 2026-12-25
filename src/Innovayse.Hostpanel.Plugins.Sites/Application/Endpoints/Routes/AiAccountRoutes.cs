using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The client's own AI account: read its state, connect or replace its key, and disconnect it. The client is the one the
/// host names for the call, never one the request names, and the key is only ever written, never sent back.
/// </summary>
internal sealed class AiAccountRoutes
{
    /// <summary>The member of the connect body that carries the key.</summary>
    private const string KeyProperty = "key";

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The AI service.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>The connected accounts.</summary>
    private readonly AiConnections _connections;

    /// <summary>Reads an account with what the AI service says about its key.</summary>
    private readonly AiAccountReader _accounts;

    /// <summary>Logger; never handed a key.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AiAccountRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">The AI service.</param>
    /// <param name="connections">The connected accounts.</param>
    /// <param name="accounts">Reads an account with what the AI service says about its key.</param>
    /// <param name="logger">Logger; never handed a key.</param>
    public AiAccountRoutes(
        PluginSettings settings, IAiSitesApi ai, AiConnections connections, AiAccountReader accounts, ILogger logger)
    {
        _settings = settings;
        _ai = ai;
        _connections = connections;
        _accounts = accounts;
        _logger = logger;
    }

    /// <summary>
    /// The state of the caller's AI account. A key the AI service refuses reads as not connected, so the builder offers to
    /// connect a new one.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account.</returns>
    public async Task<PluginReply> ReadAsync(PluginCall call, CancellationToken ct)
    {
        var owner = OwnerOf(call);
        var (state, connection) = await _accounts.ReadAsync(call.Store, owner, ct);
        var account = _settings.AiAccountUrl;
        return RouteContext.Ok(new AiAccountView(
            HasKey: connection is not null,
            Connected: state == AiAccountState.Connected,
            KeyRefused: state == AiAccountState.Refused,
            StatusText: Texts.Get(StateKey(state), call.Language),
            Code: owner,
            KeyPrefix: connection?.Key.DisplayPrefix,
            ConnectedAt: connection?.ConnectedAt,
            ApiKeysUrl: account.ApiKeysUrl(owner),
            AccountUrl: account.Url,
            AccountAddress: account.Url));
    }

    /// <summary>The words of an account's state.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The sentence key.</returns>
    internal static string StateKey(AiAccountState state) => state switch
    {
        AiAccountState.Connected => TextKeys.AiAccountConnected,
        AiAccountState.Refused => TextKeys.AiAccountKeyRefused,
        _ => TextKeys.AiAccountNotConnected,
    };

    /// <summary>
    /// Connects the caller's key, replacing an earlier one only once the AI service accepted the new one for this caller.
    /// </summary>
    /// <param name="call">The call; its body is <c>{ "key": "aik_..." }</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or a problem saying why nothing was stored.</returns>
    public async Task<PluginReply> ConnectAsync(PluginCall call, CancellationToken ct)
    {
        var owner = OwnerOf(call);
        var pasted = RouteContext.BodyOf(call) is { } body
            && body.TryGetProperty(KeyProperty, out var member)
            && member.ValueKind == JsonValueKind.String
                ? member.GetString()
                : null;
        if (!AiApiKey.TryParse(pasted, out var key))
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.BadRequest, TextKeys.AiAccountBadKey);
        }

        var verdict = await _ai.CheckKeyAsync(key, owner, ct);
        if (verdict.RefusedCode is { } code)
        {
            _logger.LogInformation("The AI service refused a key a client tried to connect: {Code} {Status}", code, verdict.Status);
            return RouteContext.Problem(call.Language, HttpStatusCode.BadRequest, RefusalKey(code, verdict.Status));
        }

        if (!verdict.Accepted)
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.ServiceUnavailable, TextKeys.AiAccountUnchecked);
        }

        await _connections.SaveAsync(call.Store, owner, key, ct);
        _logger.LogInformation("A client connected an AI key.");
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.AiAccountSaved, call.Language)));
    }

    /// <summary>Forgets the caller's key.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence.</returns>
    public async Task<PluginReply> DisconnectAsync(PluginCall call, CancellationToken ct)
    {
        await _connections.RemoveAsync(call.Store, ct);
        _logger.LogInformation("A client disconnected its AI key.");
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.AiAccountDisconnected, call.Language)));
    }

    /// <summary>The sentence of a refused key.</summary>
    /// <param name="code">The AI service's code.</param>
    /// <param name="status">The HTTP status of the refusal.</param>
    /// <returns>The sentence key.</returns>
    private static string RefusalKey(string code, int status) => code switch
    {
        AiErrorCodes.AiKeyMissing => TextKeys.AiKeyMissing,
        AiErrorCodes.AiKeyRevoked => TextKeys.AiKeyRevoked,
        AiErrorCodes.AiKeyExpired => TextKeys.AiKeyExpired,
        AiErrorCodes.AiKeyOwnerForbidden => TextKeys.AiKeyOwnerForbidden,
        _ => status == (int)HttpStatusCode.Forbidden ? TextKeys.AiKeyOwnerForbidden : TextKeys.AiKeyInvalid,
    };

    /// <summary>The owner of the client the host names for the call.</summary>
    /// <param name="call">The client area call.</param>
    /// <returns>The owner reference.</returns>
    /// <exception cref="InvalidOperationException">The call names no client, which the host's contract forbids.</exception>
    private string OwnerOf(PluginCall call) => OwnerRef.FromClientRef(
        _settings.OwnerPrefix,
        call.Caller.ClientRef
            ?? throw new InvalidOperationException("The host sent a client area call without a client, which its contract forbids."));
}
