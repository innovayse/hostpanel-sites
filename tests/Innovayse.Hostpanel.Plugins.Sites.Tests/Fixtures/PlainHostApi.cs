using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>
/// A host that offers only the base host API, as an older host does: it forwards to a <see cref="FakeHostApi"/> but is not an
/// <see cref="IPluginHostHostingApi"/>, so the plugin's type test for the hosting capability fails.
/// </summary>
public sealed class PlainHostApi : IPluginHostApi
{
    /// <summary>The host whose services and SSH access this one forwards to.</summary>
    private readonly FakeHostApi _inner;

    /// <summary>Initializes a new instance of the <see cref="PlainHostApi"/> class.</summary>
    /// <param name="inner">The host to forward to.</param>
    public PlainHostApi(FakeHostApi inner)
    {
        _inner = inner;
    }

    /// <inheritdoc />
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct) => _inner.GetProfileAsync(ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct) => _inner.ListServicesAsync(ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct) => _inner.ListInvoicesAsync(ct);

    /// <inheritdoc />
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct) =>
        _inner.IssueSshAccessAsync(serviceId, label, ct);

    /// <inheritdoc />
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct) => _inner.RevokeSshAccessAsync(serviceId, keyId, ct);
}
