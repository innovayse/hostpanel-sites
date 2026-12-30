using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// A client's credits, read through the owner's panel key: the one-time welcome gift, the balance, and the removal of the
/// key of their own a client stored in an earlier version. The plugin keeps no balance: the AI service does.
/// </summary>
internal sealed class ClientCredits
{
    /// <summary>The record of the client's store that says the welcome gift was settled.</summary>
    public const string WelcomeKey = "welcome";

    /// <summary>The record of the client's own key that earlier versions stored; it is not used any more.</summary>
    public const string OldKeyRecord = "ai-account";

    /// <summary>The panel routes of the AI service.</summary>
    private readonly IPanelApi _panel;

    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>The names the clients are known by.</summary>
    private readonly ClientDirectory _directory;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="ClientCredits"/> class.</summary>
    /// <param name="panel">The panel routes of the AI service.</param>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="directory">The names the clients are known by.</param>
    /// <param name="logger">Logger.</param>
    public ClientCredits(IPanelApi panel, PanelStore store, ClientDirectory directory, ILogger logger)
    {
        _panel = panel;
        _store = store;
        _directory = directory;
        _logger = logger;
    }

    /// <summary>
    /// Prepares a client for the panel's credits: removes a key of their own, keeps the name the owner's table shows, and gives a client seen for the first time
    /// the welcome gift. The gift's reference is the client's, so giving it twice changes nothing; a failure leaves it to
    /// the next call.
    /// </summary>
    /// <param name="call">The client area call.</param>
    /// <param name="connection">The owner's connection.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task PrepareAsync(PluginCall call, PanelConnection connection, string ownerRef, CancellationToken ct)
    {
        var clientStore = call.Store;
        await clientStore.RemoveAsync(OldKeyRecord, ct);
        await _directory.RememberNameAsync(call.Host, ownerRef, ct);
        if (await clientStore.GetAsync(WelcomeKey, ct) is not null)
        {
            return;
        }

        var gift = (await _store.SellingAsync(ct)).WelcomeCredits;
        if (gift > 0)
        {
            try
            {
                await _panel.GrantAsync(connection.Key, ownerRef, $"welcome-{OwnerRef.Hash(ownerRef)}", gift, GrantKinds.Gift, ct);
            }
            catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
            {
                // The gift was given before with the amount set then.
            }
            catch (UpstreamException ex)
            {
                _logger.LogWarning("The welcome gift could not be given: {Code} {Status} from {Origin}", ex.Code, ex.Status, ex.Origin);
                return;
            }
        }

        await clientStore.SetAsync(WelcomeKey, "settled", ct);
    }

    /// <summary>The credits a client has left.</summary>
    /// <param name="connection">The owner's connection.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The whole credits left, or null when the AI service could not say.</returns>
    public async Task<decimal?> RemainingAsync(PanelConnection connection, string ownerRef, CancellationToken ct)
    {
        try
        {
            return Math.Floor(Math.Max(0m, (await _panel.ClientAsync(connection.Key, ownerRef, ct)).Remaining));
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("A client's balance could not be read: {Code} {Status} from {Origin}", ex.Code, ex.Status, ex.Origin);
            return null;
        }
    }
}
