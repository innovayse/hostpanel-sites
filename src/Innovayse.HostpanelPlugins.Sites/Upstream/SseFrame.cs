using System.Text.Json;

namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>One server-sent event.</summary>
/// <param name="Event">The event name, e.g. <c>message.delta</c>.</param>
/// <param name="Data">The JSON data.</param>
internal sealed record SseFrame(string Event, JsonElement Data);
