using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>The host API of one client: its services, and SSH identities issued and revoked as the host would.</summary>
public sealed class FakeHostApi : IPluginHostApi
{
    /// <summary>A private key the fake hands out, recognisable in any leak check.</summary>
    public const string PrivateKey = "-----BEGIN OPENSSH PRIVATE KEY-----\nFAKEKEY\n-----END OPENSSH PRIVATE KEY-----\n";

    /// <summary>The client's services.</summary>
    public List<PluginClientService> Services { get; } = [];

    /// <summary>Issued keys still live, by key id, with their service.</summary>
    public Dictionary<Guid, int> LiveKeys { get; } = [];

    /// <summary>Every call, in order: <c>issue:{serviceId}</c>, <c>revoke:{serviceId}</c>.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>A refusal every revoke throws, or null.</summary>
    public PluginHostAccessFailure? RevokeFailure { get; set; }

    /// <summary>A refusal the next issue throws, or null.</summary>
    public PluginHostAccessFailure? IssueFailure { get; set; }

    /// <summary>Adds a service of the client.</summary>
    /// <param name="id">Service id.</param>
    /// <param name="productId">Product id.</param>
    /// <param name="status">Status.</param>
    /// <param name="domain">Domain.</param>
    /// <returns>This fake.</returns>
    public FakeHostApi With(int id, int productId, PluginServiceStatus status = PluginServiceStatus.Active, string? domain = null)
    {
        Services.Add(new PluginClientService(id, productId, status, domain ?? $"s{id}.example.test", DateTimeOffset.UnixEpoch, null));
        return this;
    }

    /// <inheritdoc />
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct) =>
        Task.FromResult<PluginClientProfile?>(new PluginClientProfile("Ada Client", "ada@example.test", "USD", "en"));

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PluginClientService>>(Services.ToList());

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PluginClientInvoice>>([]);

    /// <inheritdoc />
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct)
    {
        Calls.Add($"issue:{serviceId}");
        if (IssueFailure is { } failure)
        {
            throw new PluginHostAccessException(failure);
        }

        var key = Guid.NewGuid();
        LiveKeys[key] = serviceId;
        var domain = Services.First(s => s.Id == serviceId).Domain;
        return Task.FromResult(new PluginSshAccess(key, "sites-host", 22, $"u{serviceId}", domain, PrivateKey, null));
    }

    /// <inheritdoc />
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct)
    {
        Calls.Add($"revoke:{serviceId}");
        if (RevokeFailure is { } failure)
        {
            throw new PluginHostAccessException(failure);
        }

        LiveKeys.Remove(keyId);
        return Task.CompletedTask;
    }
}
