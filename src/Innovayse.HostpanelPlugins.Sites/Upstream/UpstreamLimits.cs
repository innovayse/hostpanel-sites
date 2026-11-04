namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>
/// How much of an upstream answer the plugin reads. Every read is bounded, because a service that streams without end
/// (a fault, or an attacker on the path) would otherwise grow the host's memory until it fails.
/// </summary>
internal static class UpstreamLimits
{
    /// <summary>The largest JSON answer read, in bytes (1 MiB): a page of 100 sites is a few tens of KiB.</summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// The largest refusal body read for its error code, in bytes (4 KiB): an <c>ErrorResponse</c> is a few hundred
    /// bytes; a larger one is not read and the code falls back to the status.
    /// </summary>
    public const int MaxErrorBodyBytes = 4 * 1024;

    /// <summary>The longest line of a chat stream, in bytes (64 KiB); a longer one ends the turn.</summary>
    public const int MaxStreamLineBytes = 64 * 1024;

    /// <summary>The largest data of one chat stream frame, in characters (256 Ki); a larger one ends the turn.</summary>
    public const int MaxStreamFrameChars = 256 * 1024;

    /// <summary>The size of one read from a stream, in bytes.</summary>
    public const int ReadChunkBytes = 8 * 1024;
}
