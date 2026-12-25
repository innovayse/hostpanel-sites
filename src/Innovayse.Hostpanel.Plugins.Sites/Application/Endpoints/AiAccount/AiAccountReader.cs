using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;

/// <summary>
/// Reads a client's AI account and asks the AI service whether it still takes the stored key, so a key revoked in the AI
/// account is not shown as connected. Only a refusal changes the answer: a service that is slow or down leaves the key
/// connected, because a page must neither wait for it nor ask the client for a new key because of it.
/// </summary>
internal sealed class AiAccountReader
{
    /// <summary>How long a page waits for the AI service's answer about a key.</summary>
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(3);

    /// <summary>The AI service.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>The connected accounts.</summary>
    private readonly AiConnections _connections;

    /// <summary>The clock the wait is measured on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="AiAccountReader"/> class.</summary>
    /// <param name="ai">The AI service.</param>
    /// <param name="connections">The connected accounts.</param>
    /// <param name="time">The clock the wait is measured on.</param>
    public AiAccountReader(IAiSitesApi ai, AiConnections connections, TimeProvider time)
    {
        _ai = ai;
        _connections = connections;
        _time = time;
    }

    /// <summary>The account of a client.</summary>
    /// <param name="store">The client's store.</param>
    /// <param name="ownerRef">The client's owner reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account and its state.</returns>
    public async Task<AiAccountStatus> ReadAsync(IPluginStore store, string ownerRef, CancellationToken ct)
    {
        if (await _connections.FindAsync(store, ownerRef, ct) is not { } connection)
        {
            return new AiAccountStatus(AiAccountState.NotConnected, null);
        }

        var refused = await IsRefusedAsync(connection, ownerRef, ct);
        return new AiAccountStatus(refused ? AiAccountState.Refused : AiAccountState.Connected, connection);
    }

    /// <summary>Whether the AI service refuses a key; false when it takes the key or does not answer in time.</summary>
    /// <param name="connection">The stored key.</param>
    /// <param name="ownerRef">The client's owner reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True for a refused key.</returns>
    private async Task<bool> IsRefusedAsync(AiConnection connection, string ownerRef, CancellationToken ct)
    {
        using var limit = new CancellationTokenSource(CheckLimit, _time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(ct, limit.Token);
        try
        {
            return (await _ai.CheckKeyAsync(connection.Key, ownerRef, either.Token)).RefusedCode is not null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
