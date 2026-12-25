namespace Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

/// <summary>What the AI service says about a key a client wants to connect.</summary>
/// <param name="Accepted">Whether the service took the key for the owner.</param>
/// <param name="RefusedCode">
/// The service's error code when it refused the key, or null when the key was accepted or could not be checked.
/// </param>
/// <param name="Status">The HTTP status of a refusal; 0 otherwise.</param>
internal sealed record AiKeyVerdict(bool Accepted, string? RefusedCode, int Status)
{
    /// <summary>Gets the verdict of a key the service took.</summary>
    public static AiKeyVerdict Taken { get; } = new(true, null, 0);

    /// <summary>Gets the verdict of a key the service could not judge: it was not reached or answered something else.</summary>
    public static AiKeyVerdict Unchecked { get; } = new(false, null, 0);
}
