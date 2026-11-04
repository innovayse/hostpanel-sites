using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

/// <summary>One server-sent event.</summary>
/// <param name="Event">The event name.</param>
/// <param name="Data">The JSON data.</param>
internal sealed record SseFrame(string Event, JsonElement Data);
