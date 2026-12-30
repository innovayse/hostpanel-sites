using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>
/// The host API of one client: its services, SSH identities issued and revoked, and the websites and databases of its
/// hosting account, as the host would keep them (a database's password is returned once, on creation).
/// </summary>
public sealed class FakeHostApi : IPluginHostHostingApi, IPluginHostSalesApi
{
    /// <summary>A private key the fake hands out, recognisable in any leak check.</summary>
    public const string PrivateKey = "-----BEGIN OPENSSH PRIVATE KEY-----\nFAKEKEY\n-----END OPENSSH PRIVATE KEY-----\n";

    /// <summary>The prefix of every database password the fake hands out, recognisable in any leak check.</summary>
    public const string PasswordPrefix = "FAKE-DB-PASSWORD-";

    /// <summary>The client's services.</summary>
    public List<PluginClientService> Services { get; } = [];

    /// <summary>Issued keys still live, by key id, with their service.</summary>
    public Dictionary<Guid, int> LiveKeys { get; } = [];

    /// <summary>
    /// Every call, in order: <c>issue:{serviceId}</c>, <c>revoke:{serviceId}</c>, <c>capabilities:{serviceId}</c>,
    /// <c>website:{hostname}</c>, <c>database:{label}</c> and <c>removeDatabase:{label}</c>.
    /// </summary>
    public List<string> Calls { get; } = [];

    /// <summary>What the hosting account can do; by default everything, with PHP 8.2, 8.3 and 8.4.</summary>
    public PluginHostingCapabilities Capabilities { get; set; } = new(true, true, true, ["8.2", "8.3", "8.4"], []);

    /// <summary>The websites of the account, by host name, with the specification they were last ensured with.</summary>
    public Dictionary<string, PluginWebsiteSpec> Websites { get; } = new(StringComparer.Ordinal);

    /// <summary>The databases of the account, by label.</summary>
    public Dictionary<string, PluginDatabase> Databases { get; } = new(StringComparer.Ordinal);

    /// <summary>A refusal every revoke throws, or null.</summary>
    public PluginHostAccessFailure? RevokeFailure { get; set; }

    /// <summary>A refusal the next issue throws, or null.</summary>
    public PluginHostAccessFailure? IssueFailure { get; set; }

    /// <summary>Services whose product the operator did not bind to the plugin: the host refuses them every hosting call.</summary>
    public HashSet<int> NotBound { get; } = [];

    /// <summary>A refusal the capability check throws, or null.</summary>
    public PluginHostAccessFailure? CapabilitiesFailure { get; set; }

    /// <summary>A refusal every website call throws, or null.</summary>
    public PluginHostAccessFailure? WebsiteFailure { get; set; }

    /// <summary>A refusal every database creation throws, or null.</summary>
    public PluginHostAccessFailure? DatabaseFailure { get; set; }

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

    /// <summary>Marks a service as one whose product the operator did not bind to the plugin.</summary>
    /// <param name="id">Service id.</param>
    /// <returns>This fake.</returns>
    public FakeHostApi WithoutBinding(int id)
    {
        NotBound.Add(id);
        return this;
    }

    /// <summary>Puts a database in the account as an earlier attempt would have left it: its password is no longer known.</summary>
    /// <param name="label">What the database is for.</param>
    /// <returns>The database.</returns>
    public PluginDatabase Leave(string label)
    {
        var database = new PluginDatabase(Guid.NewGuid(), $"db_{Databases.Count}", $"dbu_{Databases.Count}", "db-host", 3306, null);
        Databases[label] = database;
        return database;
    }

    /// <summary>The plugin's offers, by key.</summary>
    public Dictionary<string, PluginOffer> Offers { get; } = new(StringComparer.Ordinal);

    /// <summary>A refusal every offer save throws, or null.</summary>
    public PluginHostAccessFailure? OfferSaveFailure { get; set; }

    /// <summary>The specs saved, in order.</summary>
    public List<PluginOfferSpec> SavedOffers { get; } = [];

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginOffer>> ListOffersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PluginOffer>>(Offers.Values.OrderBy(offer => offer.Price).ToList());

    /// <inheritdoc />
    public Task<PluginOffer> SaveOfferAsync(PluginOfferSpec spec, CancellationToken ct)
    {
        if (OfferSaveFailure is { } failure)
        {
            throw new PluginHostAccessException(failure);
        }

        SavedOffers.Add(spec);
        var offer = new PluginOffer(
            spec.Key, 100 + Offers.Count, spec.Name, spec.Description, spec.Price, "USD", spec.Active, $"/checkout/{spec.Key}", spec.Metadata);
        Offers[spec.Key] = offer;
        return Task.FromResult(offer);
    }

    /// <inheritdoc />
    public Task RemoveOfferAsync(string key, CancellationToken ct) =>
        Offers.Remove(key) ? Task.CompletedTask : throw new PluginHostAccessException(PluginHostAccessFailure.NotFound);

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

    /// <inheritdoc />
    public Task<PluginHostingCapabilities> GetHostingCapabilitiesAsync(int serviceId, CancellationToken ct)
    {
        Calls.Add($"capabilities:{serviceId}");
        if (NotBound.Contains(serviceId))
        {
            throw new PluginHostAccessException(PluginHostAccessFailure.NotAllowed);
        }

        return CapabilitiesFailure is { } failure
            ? throw new PluginHostAccessException(failure)
            : Task.FromResult(Capabilities);
    }

    /// <inheritdoc />
    public Task<PluginWebsite> EnsureWebsiteAsync(int serviceId, PluginWebsiteSpec spec, CancellationToken ct)
    {
        Calls.Add($"website:{spec.Hostname}");
        if (WebsiteFailure is { } failure)
        {
            throw new PluginHostAccessException(failure);
        }

        Websites[spec.Hostname] = spec;
        return Task.FromResult(new PluginWebsite(Guid.NewGuid(), spec.Hostname, spec.DocumentRoot, $"/home/u{serviceId}/{spec.DocumentRoot}", spec.PhpVersion)
        {
            PhpCliPath = spec.PhpVersion is null ? null : $"/usr/bin/php{spec.PhpVersion}",
        });
    }

    /// <inheritdoc />
    public Task RemoveWebsiteAsync(int serviceId, Guid websiteId, CancellationToken ct) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<PluginDatabase> EnsureDatabaseAsync(int serviceId, string label, CancellationToken ct)
    {
        Calls.Add($"database:{label}");
        if (Databases.TryGetValue(label, out var existing))
        {
            // The host answers an existing database without its password: it keeps no readable copy.
            return Task.FromResult(existing with { Password = null });
        }

        if (DatabaseFailure is { } failure)
        {
            throw new PluginHostAccessException(failure);
        }

        var created = new PluginDatabase(Guid.NewGuid(), $"db_{Databases.Count}", $"dbu_{Databases.Count}", "db-host", 3306, $"{PasswordPrefix}{Databases.Count}");
        Databases[label] = created;
        return Task.FromResult(created);
    }

    /// <inheritdoc />
    public Task RemoveDatabaseAsync(int serviceId, Guid databaseId, CancellationToken ct)
    {
        var label = Databases.First(pair => pair.Value.Id == databaseId).Key;
        Calls.Add($"removeDatabase:{label}");
        Databases.Remove(label);
        return Task.CompletedTask;
    }
}
