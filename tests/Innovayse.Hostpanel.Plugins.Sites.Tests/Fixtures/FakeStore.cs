using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>The plugin store of one client, in memory: text values by key, as the host keeps them.</summary>
public sealed class FakeStore : IPluginStore
{
    /// <summary>The stored values, by key.</summary>
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<string?> GetAsync(string key, CancellationToken ct)
    {
        Check(key);
        return Task.FromResult(Values.GetValueOrDefault(key));
    }

    /// <inheritdoc />
    public Task SetAsync(string key, string value, CancellationToken ct)
    {
        Check(key);
        Values[key] = value;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RemoveAsync(string key, CancellationToken ct)
    {
        Check(key);
        return Task.FromResult(Values.Remove(key));
    }

    /// <summary>A stored value, parsed as the JSON the plugin writes.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The JSON.</returns>
    public JsonElement Json(string key)
    {
        using var document = JsonDocument.Parse(Values[key]);
        return document.RootElement.Clone();
    }

    /// <summary>Every stored value as text, for leak checks.</summary>
    /// <returns>The text.</returns>
    public string Dump() => string.Join("\n", Values.Select(pair => $"{pair.Key}={pair.Value}"));

    /// <summary>Refuses a key the host would refuse.</summary>
    /// <param name="key">The store key the plugin asked for.</param>
    /// <exception cref="ArgumentException">The key is empty or longer than 200 characters.</exception>
    private static void Check(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 200)
        {
            throw new ArgumentException("The host refuses keys longer than 200 characters.", nameof(key));
        }
    }
}
