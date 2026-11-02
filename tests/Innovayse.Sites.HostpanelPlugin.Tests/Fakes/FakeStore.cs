using System.Text.Json;
using Innovayse.SDK.Plugins.Endpoints;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

/// <summary>The plugin store of one client, in memory.</summary>
public sealed class FakeStore : IPluginStore
{
    /// <summary>The stored values, by key.</summary>
    public Dictionary<string, JsonElement> Values { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<JsonElement?> GetAsync(string key, CancellationToken ct)
    {
        Check(key);
        return Task.FromResult<JsonElement?>(Values.TryGetValue(key, out var value) ? value : null);
    }

    /// <inheritdoc />
    public Task SetAsync(string key, JsonElement value, CancellationToken ct)
    {
        Check(key);
        Values[key] = value.Clone();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(string key, CancellationToken ct)
    {
        Check(key);
        Values.Remove(key);
        return Task.CompletedTask;
    }

    /// <summary>Every stored value as text, for leak checks.</summary>
    /// <returns>The text.</returns>
    public string Dump() => string.Join("\n", Values.Select(pair => $"{pair.Key}={pair.Value.GetRawText()}"));

    private static void Check(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 200)
        {
            throw new ArgumentException("The host refuses keys longer than 200 characters.", nameof(key));
        }
    }
}
