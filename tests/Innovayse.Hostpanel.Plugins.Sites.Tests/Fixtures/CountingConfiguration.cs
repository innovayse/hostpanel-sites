using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>A configuration that counts how many keys were read through it, so a test can see how often a type reads its settings.</summary>
public sealed class CountingConfiguration : IConfiguration
{
    /// <summary>The configuration that holds the values.</summary>
    private readonly IConfiguration _inner;

    /// <summary>Initializes a new instance of the <see cref="CountingConfiguration"/> class.</summary>
    /// <param name="inner">The configuration that holds the values.</param>
    public CountingConfiguration(IConfiguration inner)
    {
        _inner = inner;
    }

    /// <summary>Gets how many keys were read.</summary>
    public int Reads { get; private set; }

    /// <inheritdoc />
    public string? this[string key]
    {
        get
        {
            Reads++;
            return _inner[key];
        }

        set => _inner[key] = value;
    }

    /// <inheritdoc />
    public IEnumerable<IConfigurationSection> GetChildren() => _inner.GetChildren();

    /// <inheritdoc />
    public IChangeToken GetReloadToken() => _inner.GetReloadToken();

    /// <inheritdoc />
    public IConfigurationSection GetSection(string key) => _inner.GetSection(key);
}
