using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;

/// <summary>
/// The calls of the AI service that connect this panel to the owner's account and keep the clients' credit balances. The
/// device flow needs no key; every other call carries the panel's key. A failure is an <see cref="UpstreamException"/>.
/// </summary>
internal interface IPanelApi
{
    /// <summary>Opens a device session.</summary>
    /// <param name="panelName">The panel's name, shown to the approving owner.</param>
    /// <param name="panelUrl">The panel's address, shown to the approving owner.</param>
    /// <param name="previousPrefix">The owner reference prefix this installation already uses, or null when it uses none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session.</returns>
    public Task<DeviceSession> StartSessionAsync(string panelName, string panelUrl, string? previousPrefix, CancellationToken ct);

    /// <summary>Asks whether a session was approved; an approval is answered once, with the key.</summary>
    /// <param name="deviceCode">The session's secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public Task<DeviceToken> PollAsync(string deviceCode, CancellationToken ct);

    /// <summary>The owner's account.</summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account.</returns>
    public Task<PanelAccount> AccountAsync(AiApiKey key, CancellationToken ct);

    /// <summary>A page of the clients' balances.</summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="page">1-based page.</param>
    /// <param name="pageSize">The most clients on the page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    public Task<PanelClientPage> ClientsAsync(AiApiKey key, int page, int pageSize, CancellationToken ct);

    /// <summary>One client's balance, zeros for a client the service does not know.</summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance.</returns>
    public Task<PanelClient> ClientAsync(AiApiKey key, string ownerRef, CancellationToken ct);

    /// <summary>Grants credits to a client, once per reference: the same grant again answers as the first.</summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="reference">The grant's reference.</param>
    /// <param name="credits">The credits.</param>
    /// <param name="kind">One of <see cref="GrantKinds"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">409 when the reference holds a different grant, or the call failed.</exception>
    public Task GrantAsync(AiApiKey key, string ownerRef, string reference, int credits, string kind, CancellationToken ct);

    /// <summary>One grant of a client.</summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="reference">The grant's reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The grant, or null when there is none.</returns>
    public Task<PanelGrant?> FindGrantAsync(AiApiKey key, string ownerRef, string reference, CancellationToken ct);

    /// <summary>
    /// Takes back the unspent part of a grant until the total taken back reaches a target. Credits a running turn holds are
    /// left with the client, so less than the target may be taken.
    /// </summary>
    /// <param name="key">The panel's key.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="reference">The grant's reference.</param>
    /// <param name="credits">The cumulative target.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the grant stands at.</returns>
    public Task<PanelRefund> RefundGrantAsync(AiApiKey key, string ownerRef, string reference, int credits, CancellationToken ct);
}
