namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// The one lock of every change to the connection and to what is on sale, so that two admin calls cannot leave packs on
/// sale after a disconnect or lose the list of those waiting. Whoever holds it reads the connection anew. It is one for
/// the process because the host builds a new plugin instance for each call.
/// </summary>
internal static class ConnectionGate
{
    /// <summary>Held while the connection or the packs on sale are read to be changed.</summary>
    public static SemaphoreSlim Changes { get; } = new(1, 1);
}
