namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>A device flow session the AI service opened so an owner can connect this panel.</summary>
/// <param name="DeviceCode">The secret the plugin polls with; never shown, logged or returned to a browser.</param>
/// <param name="UserCode">The short code the owner sees and approves.</param>
/// <param name="VerificationUrl">The page of the AI service that approves the code.</param>
/// <param name="ExpiresAt">When the session stops being usable.</param>
/// <param name="PollSeconds">How long to wait between two polls.</param>
internal sealed record DeviceSession(string DeviceCode, string UserCode, string VerificationUrl, DateTimeOffset ExpiresAt, int PollSeconds)
{
    /// <summary>Describes the session without its secret.</summary>
    /// <returns>The user code.</returns>
    public override string ToString() => $"session {UserCode}";
}
