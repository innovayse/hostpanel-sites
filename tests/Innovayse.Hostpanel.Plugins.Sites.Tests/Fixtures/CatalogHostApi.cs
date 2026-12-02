using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>A host that offers its product catalog, as an admin call's host does from SDK 3.18: it knows the products it was given and records each batch asked for.</summary>
public sealed class CatalogHostApi : IPluginHostCatalogApi
{
    /// <summary>The host the base API forwards to.</summary>
    private readonly PlainHostApi _inner = new(new FakeHostApi());

    /// <summary>The products the host knows, by id.</summary>
    public Dictionary<int, string> Products { get; } = [];

    /// <summary>The ids of each batch asked for, in order.</summary>
    public List<int[]> Batches { get; } = [];

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct)
    {
        if (productIds.Count > IPluginHostCatalogApi.MaxProductIds)
        {
            throw new ArgumentException("Too many product ids.", nameof(productIds));
        }

        Batches.Add([.. productIds]);
        IReadOnlyList<PluginProduct> found = [.. productIds.Where(Products.ContainsKey).Select(id => new PluginProduct(id, Products[id]))];
        return Task.FromResult(found);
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
