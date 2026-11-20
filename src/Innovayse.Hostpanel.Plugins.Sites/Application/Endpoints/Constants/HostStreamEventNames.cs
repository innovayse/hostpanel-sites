namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>
/// The stream event names the hostpanel host writes itself and refuses from a plugin. Mirrors the host's
/// <c>PluginStreamEvent</c> enum (<c>Innovayse.Hostpanel.Application.Plugins.Common.Enums</c>, the lower-case member
/// names, compared ignoring case by <c>PluginEventStream.ReservedNames</c>): a plugin event with one of these names
/// makes the host throw, log the plugin as failed and end the turn with its generic error. The SDK does not publish the
/// list, so it is copied here; when the host adds a reserved name, add it here too.
/// </summary>
internal static class HostStreamEventNames
{
    /// <summary>The host's failure event, written when a plugin throws mid-stream or the call times out.</summary>
    public const string Error = "error";

    /// <summary>The host's end event, written after its <see cref="Error"/>; a stream that ends cleanly gets nothing more.</summary>
    public const string Done = "done";

    /// <summary>Every reserved name, compared ignoring case as the host compares them.</summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string>([Error, Done], StringComparer.OrdinalIgnoreCase);
}
