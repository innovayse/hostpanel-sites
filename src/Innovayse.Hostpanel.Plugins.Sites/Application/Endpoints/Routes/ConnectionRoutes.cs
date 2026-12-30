using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The owner's connection to the AI service, on the admin overview: start a device session, poll it until the owner
/// approved, keep the key encrypted, disconnect, and read the owner's balance and the clients' balances with it. Packs are
/// on sale only while connected, and another organization is not connected silently while clients of the previous one
/// still have credits. The key and the device code never reach a browser or a log.
/// </summary>
internal sealed class ConnectionRoutes
{
    /// <summary>How many clients' balances the admin table reads: the first page.</summary>
    private const int ClientsShown = 100;

    /// <summary>The characters of an owner reference that name a client nothing else is known of.</summary>
    private const int ShortReferenceLength = 8;

    /// <summary>How long after its expiry a session is still asked about: one approved in its last seconds can be collected for a minute more.</summary>
    private static readonly TimeSpan CollectAllowance = TimeSpan.FromMinutes(1);

    /// <summary>The time left to keep an approval after the AI service's own limit for answering the poll.</summary>
    private static readonly TimeSpan SaveAllowance = TimeSpan.FromSeconds(10);

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The panel routes of the AI service.</summary>
    private readonly IPanelApi _panel;

    /// <summary>The site service, asked which prefix the sites here use.</summary>
    private readonly ISitesApi _sites;

    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>The names the clients are known by.</summary>
    private readonly ClientDirectory _directory;

    /// <summary>Keeps packs on sale only while connected.</summary>
    private readonly PackSale _packs;

    /// <summary>Encrypts the secrets.</summary>
    private readonly IPanelSecretProtector _protector;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Logger; never handed a secret.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ConnectionRoutes"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="panel">The panel routes of the AI service.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="directory">The names the clients are known by.</param>
    /// <param name="packs">Keeps packs on sale only while connected.</param>
    /// <param name="protector">Encrypts the secrets.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">Logger; never handed a secret.</param>
    public ConnectionRoutes(
        PluginSettings settings,
        IPanelApi panel,
        ISitesApi sites,
        PanelStore store,
        ClientDirectory directory,
        PackSale packs,
        IPanelSecretProtector protector,
        TimeProvider time,
        ILogger logger)
    {
        _settings = settings;
        _panel = panel;
        _sites = sites;
        _store = store;
        _directory = directory;
        _packs = packs;
        _protector = protector;
        _time = time;
        _logger = logger;
    }

    /// <summary>
    /// The state of the connection; a session that waits is polled when its wait has passed, and the packs are brought in
    /// line with it, which also repeats a change the host refused earlier.
    /// </summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection.</returns>
    public async Task<PluginReply> ReadAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            await AdvanceAsync(ct);
            var pending = await _store.PendingAsync(ct);
            var connection = await _store.ConnectionAsync(ct);
            if (connection is null)
            {
                await _packs.TakeOffAsync(call.Host, ct);
            }
            else
            {
                await _packs.PutBackAsync(call.Host, ct);
            }

            var waiting = pending is { Outcome: null };
            var state = waiting ? ConnectionStates.Pending
                : pending?.Outcome == ConnectionStates.SwitchConflict ? ConnectionStates.SwitchConflict
                : connection is not null ? ConnectionStates.Connected
                : pending?.Outcome ?? ConnectionStates.None;
            var switching = state == ConnectionStates.SwitchConflict ? pending : null;
            return RouteContext.Ok(new ConnectionView(
                state,
                Texts.Get(StatusKey(state), call.Language),
                connection is not null,
                connection?.OrganizationName ?? string.Empty,
                waiting ? pending!.UserCode : string.Empty,
                waiting ? pending!.VerificationUrl : string.Empty,
                switching?.LeftOrganization ?? string.Empty,
                switching?.LeftUnspent is { } unspent ? CreditNumbers.Whole(unspent, call.Language) : string.Empty,
                state == ConnectionStates.PrefixConflict ? await _store.OwnerPrefixAsync(ct) : string.Empty));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>Opens a device session, replacing one that waits; an earlier connection stays until the new one is approved.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The approval page and the code, or why no session was opened.</returns>
    public async Task<PluginReply> StartAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            if (_settings.ClientPortalUrl is not { } portal)
            {
                return RouteContext.Problem(call.Language, HttpStatusCode.Conflict, TextKeys.ConnectionNoPortalUrl);
            }

            var session = await _panel.StartSessionAsync(portal.Host, portal.GetLeftPart(UriPartial.Authority), await PreviousPrefixAsync(ct), ct);
            // Plain http only beside an AI service that is itself reached over http, which the settings allow for local hosts alone.
            if (!Uri.TryCreate(session.VerificationUrl, UriKind.Absolute, out var url)
                || !(url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && _settings.AiApi.BaseUrl.Scheme == Uri.UriSchemeHttp)))
            {
                _logger.LogError("The AI service answered an approval page that is not an acceptable web address.");
                return RouteContext.Problem(call.Language, HttpStatusCode.BadGateway, TextKeys.ConnectionUnreadable);
            }

            var poll = Math.Max(1, session.PollSeconds);
            await _store.SavePendingAsync(
                new PendingConnection(
                    _protector.Protect(session.DeviceCode),
                    session.UserCode,
                    session.VerificationUrl,
                    session.ExpiresAt,
                    poll,
                    _time.GetUtcNow().AddSeconds(poll)),
                ct);
            return RouteContext.Ok(new ConnectionStartView(
                session.VerificationUrl, Texts.Get(TextKeys.ConnectionApproveCode, call.Language, session.UserCode)));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>
    /// Forgets the key and any session and takes the packs off sale; the prefix the sites were made under is kept, and what
    /// clients still hold is written down first.
    /// </summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence.</returns>
    public async Task<PluginReply> DisconnectAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            if (await _store.ConnectionAsync(ct) is { } connection)
            {
                await _store.SaveDepartedAsync(
                    new DepartedAccount(connection.OwnerPrefix, connection.OrganizationName, await SoldUnspentAsync(connection, ct)), ct);
            }

            await _store.DisconnectAsync(ct);
            _logger.LogInformation("An administrator disconnected the AI account.");
            var hidden = await _packs.TakeOffAsync(call.Host, ct);
            return RouteContext.Ok(new MessageView(Texts.Get(
                hidden ? TextKeys.ConnectionDisconnected : TextKeys.ConnectionDisconnectedPacksShown, call.Language)));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>Connects the approved account although clients of the previous one still have credits.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or why nothing was switched.</returns>
    /// <exception cref="UpstreamException">The site service could not say whether sites would be orphaned.</exception>
    public async Task<PluginReply> SwitchAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            if (await _store.PendingAsync(ct) is not { Outcome: ConnectionStates.SwitchConflict, KeyCipher: not null } pending)
            {
                return RouteContext.Problem(call.Language, HttpStatusCode.Conflict, TextKeys.ConnectionNothingToSwitch);
            }

            if (!await AdoptAsync(pending with { Outcome = null }, confirmed: true, ct))
            {
                return RouteContext.Problem(
                    call.Language, HttpStatusCode.Conflict, TextKeys.ConnectionPrefixConflict, pending.Prefix!, await _store.OwnerPrefixAsync(ct));
            }

            await _packs.PutBackAsync(call.Host, ct);
            return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.ConnectionConnected, call.Language)));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>The owner's balance and the warnings about it.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account; empty values while not connected.</returns>
    public async Task<PluginReply> AccountAsync(PluginCall call, CancellationToken ct)
    {
        var none = new AccountView(string.Empty, string.Empty, string.Empty, string.Empty, false, false, false, false);
        if (await _store.ConnectionAsync(ct) is not { } connection)
        {
            return RouteContext.Ok(none);
        }

        try
        {
            var account = await _panel.AccountAsync(connection.Key, ct);
            var threshold = (await _store.SellingAsync(ct)).LowBalance;
            return RouteContext.Ok(new AccountView(
                CreditNumbers.Whole(account.Balance, call.Language),
                CreditNumbers.Whole(account.SoldUnspent, call.Language),
                CreditNumbers.Whole(account.UsedThisMonth, call.Language),
                account.AddCreditsUrl,
                Low: threshold > 0 && account.Balance < threshold,
                Short: account.Balance < account.SoldUnspent,
                Refused: false,
                Unreadable: false));
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The owner's balance could not be read: {Code} {Status} from {Origin}", ex.Code, ex.Status, ex.Origin);
            var refused = ex.Status is (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden;
            return RouteContext.Ok(none with { Refused = refused, Unreadable = !refused });
        }
    }

    /// <summary>The clients' balances.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The first page of clients; none while not connected.</returns>
    public async Task<PluginReply> ClientsAsync(PluginCall call, CancellationToken ct)
    {
        if (await _store.ConnectionAsync(ct) is not { } connection)
        {
            return RouteContext.Ok(new ClientBalancesView([]));
        }

        var page = await _panel.ClientsAsync(connection.Key, 1, ClientsShown, ct);
        var known = await _directory.FindAsync(page.Items.Select(client => client.OwnerRef).ToList(), ct);
        return RouteContext.Ok(new ClientBalancesView(page.Items
            .Select(client => new ClientBalanceView(
                Label(client.OwnerRef, known.GetValueOrDefault(client.OwnerRef), call.Language),
                CreditNumbers.Exact(client.Granted, call.Language),
                CreditNumbers.Exact(client.Spent, call.Language),
                CreditNumbers.Exact(client.Remaining, call.Language),
                client.LastUsedAt))
            .ToList()));
    }

    /// <summary>How the owner reads one client: by name, else by client number, else by the start of its reference.</summary>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="entry">What is known of the client, or null.</param>
    /// <param name="language">The admin's language.</param>
    /// <returns>The label.</returns>
    private static string Label(string ownerRef, ClientEntry? entry, string language)
    {
        if (entry?.Name is { } name)
        {
            return name;
        }

        if (entry?.Number is { } number)
        {
            return Texts.Get(TextKeys.ClientNumbered, language, number);
        }

        var hash = OwnerRef.Hash(ownerRef);
        return hash[..Math.Min(ShortReferenceLength, hash.Length)];
    }

    /// <summary>
    /// The prefix this installation really uses, for the AI service to give it back: the last connection's, else the
    /// configured one when sites were made under it; null on a fresh installation.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The prefix, or null.</returns>
    /// <exception cref="UpstreamException">The site service could not say whether it has sites under the prefix.</exception>
    private async Task<string?> PreviousPrefixAsync(CancellationToken ct) =>
        await _store.ConnectedPrefixAsync(ct)
            ?? (await _sites.HasSitesOfPrefixAsync(_settings.OwnerPrefix, ct) ? _settings.OwnerPrefix : null);

    /// <summary>The sentence of a state.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The sentence key.</returns>
    private static string StatusKey(string state) => state switch
    {
        ConnectionStates.Pending => TextKeys.ConnectionPending,
        ConnectionStates.Connected => TextKeys.ConnectionConnected,
        ConnectionStates.Denied => TextKeys.ConnectionDenied,
        ConnectionStates.Expired => TextKeys.ConnectionExpired,
        ConnectionStates.SwitchConflict => TextKeys.ConnectionSwitchHeld,
        ConnectionStates.PrefixConflict => TextKeys.ConnectionPrefixMismatch,
        _ => TextKeys.ConnectionNone,
    };

    /// <summary>
    /// Moves a waiting session on: polls it when due, and takes an approved key in use. The next poll is written down before
    /// the poll, and an ended session is not written over an approval another call received, because the key is sent once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task AdvanceAsync(CancellationToken ct)
    {
        if (await _store.PendingAsync(ct) is not { Outcome: null } pending)
        {
            return;
        }

        try
        {
            if (pending.KeyCipher is null && await PollAsync(pending, ct) is { } approved)
            {
                pending = approved;
            }

            if (pending.KeyCipher is not null)
            {
                await AdoptAsync(pending, confirmed: false, ct);
            }
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The connection could not be moved on: {Code} {Status} from {Origin}", ex.Code, ex.Status, ex.Origin);
        }
    }

    /// <summary>Polls a session that is due.</summary>
    /// <param name="pending">The session.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session with its approval, or null when there is none yet or it ended.</returns>
    private async Task<PendingConnection?> PollAsync(PendingConnection pending, CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        if (now >= pending.ExpiresAt + CollectAllowance || _protector.Unprotect(pending.DeviceCipher) is not { } deviceCode)
        {
            await EndAsync(ConnectionStates.Expired, ct);
            return null;
        }

        if (now < pending.NextPollAt)
        {
            return null;
        }

        await _store.SavePendingAsync(pending with { NextPollAt = now.AddSeconds(pending.PollSeconds) }, ct);

        // The key is handed out once: from here an administrator who leaves the page must not lose it.
        using var finish = new CancellationTokenSource(_settings.AiApi.Timeout + SaveAllowance, _time);
        var token = await _panel.PollAsync(deviceCode, finish.Token);
        switch (token)
        {
            case { Status: DeviceToken.Approved, ApiKey: { } key, OwnerRefPrefix: { } prefix }:
                var approved = pending with
                {
                    KeyCipher = _protector.Protect(key),
                    Prefix = prefix,
                    OrganizationName = token.OrganizationName ?? string.Empty,
                };
                await _store.SavePendingAsync(approved, finish.Token);
                return approved;
            case { Status: DeviceToken.Denied }:
                await EndAsync(ConnectionStates.Denied, finish.Token);
                return null;
            case { Status: DeviceToken.Expired }:
                await EndAsync(ConnectionStates.Expired, finish.Token);
                return null;
            default:
                return null;
        }
    }

    /// <summary>Ends the waiting session, unless an approval arrived meanwhile.</summary>
    /// <param name="outcome">How it ended.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task EndAsync(string outcome, CancellationToken ct)
    {
        if (await _store.PendingAsync(ct) is { Outcome: null, KeyCipher: null } current)
        {
            await _store.SavePendingAsync(current with { Outcome = outcome }, ct);
        }
    }

    /// <summary>The credits an account's clients have not used.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits, or null when the AI service could not say.</returns>
    private async Task<decimal?> SoldUnspentAsync(PanelConnection connection, CancellationToken ct)
    {
        try
        {
            return (await _panel.AccountAsync(connection.Key, ct)).SoldUnspent;
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("What the clients still hold could not be read: {Code} {Status} from {Origin}", ex.Code, ex.Status, ex.Origin);
            return null;
        }
    }

    /// <summary>
    /// The account that connecting under a prefix would leave behind with credits still held: the one connected now, else
    /// the one written down at the last disconnect. Credits that cannot be read count as held.
    /// </summary>
    /// <param name="prefix">The prefix of the account to be connected.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account left behind, or null when nothing is.</returns>
    private async Task<DepartedAccount?> LeftBehindAsync(string prefix, CancellationToken ct)
    {
        if (await _store.ConnectedPrefixAsync(ct) is not { } last || last == prefix)
        {
            return null;
        }

        DepartedAccount left;
        if (await _store.ConnectionAsync(ct) is { } connection)
        {
            left = new DepartedAccount(last, connection.OrganizationName, await SoldUnspentAsync(connection, ct));
        }
        else
        {
            left = await _store.DepartedAsync(ct) is { } departed && departed.Prefix == last
                ? departed
                : new DepartedAccount(last, string.Empty, null);
        }

        return left.SoldUnspent <= 0m ? null : left;
    }

    /// <summary>
    /// Takes an approved key in use, unless its prefix would orphan sites made here or, without a confirmation, clients of
    /// the previous account still hold credits. A check the site service cannot answer throws and keeps the approval for
    /// the next read.
    /// </summary>
    /// <param name="approved">The approved session.</param>
    /// <param name="confirmed">Whether the administrator confirmed leaving the previous account's credits.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>False when the prefix refused the key.</returns>
    private async Task<bool> AdoptAsync(PendingConnection approved, bool confirmed, CancellationToken ct)
    {
        var prefix = approved.Prefix!;
        var current = await _store.OwnerPrefixAsync(ct);
        if (!OwnerRef.IsValidPrefix(prefix) || (prefix != current && await _sites.HasSitesOfPrefixAsync(current, ct)))
        {
            _logger.LogWarning("The approved account's reference prefix is not the one the sites here use; nothing was connected.");
            await _store.SavePendingAsync(approved with { Outcome = ConnectionStates.PrefixConflict, KeyCipher = null }, ct);
            return false;
        }

        if (!confirmed && await LeftBehindAsync(prefix, ct) is { } left)
        {
            _logger.LogWarning("Clients of the previous AI account still have credits; the new one waits for a confirmation.");
            await _store.SavePendingAsync(
                approved with { Outcome = ConnectionStates.SwitchConflict, LeftOrganization = left.OrganizationName, LeftUnspent = left.SoldUnspent },
                ct);
            return true;
        }

        await _store.SaveConnectionAsync(approved.KeyCipher!, prefix, approved.OrganizationName ?? string.Empty, ct);
        await _store.ForgetPendingAsync(ct);
        _logger.LogInformation("The AI account was connected.");
        return true;
    }
}
