using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>Reads the JSON payload of a <see cref="PluginEvent"/>.</summary>
public static class PluginEventJson
{
    /// <summary>The event's data, parsed.</summary>
    /// <param name="pluginEvent">The event.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement Json(this PluginEvent pluginEvent)
    {
        using var document = JsonDocument.Parse(pluginEvent.Data);
        return document.RootElement.Clone();
    }
}
