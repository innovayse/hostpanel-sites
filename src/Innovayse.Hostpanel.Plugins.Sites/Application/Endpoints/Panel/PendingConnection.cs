namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>A connection that is being made: the open device session and, once approved, the key still to be taken in use.</summary>
/// <param name="DeviceCipher">The encrypted device code.</param>
/// <param name="UserCode">The code the owner approves.</param>
/// <param name="VerificationUrl">Where the code is approved.</param>
/// <param name="ExpiresAt">When the session runs out.</param>
/// <param name="PollSeconds">The wait between two polls.</param>
/// <param name="NextPollAt">The earliest time of the next poll.</param>
/// <param name="Outcome">Why the session ended without a connection, as <see cref="ConnectionStates"/> names it; null while it goes on.</param>
/// <param name="KeyCipher">The encrypted key of an approval not yet taken in use.</param>
/// <param name="Prefix">The approval's owner reference prefix.</param>
/// <param name="OrganizationName">The approval's organization.</param>
/// <param name="LeftOrganization">The previous organization whose clients still have credits, on a switch conflict.</param>
/// <param name="LeftUnspent">Those credits, or null when they could not be read.</param>
internal sealed record PendingConnection(
    string DeviceCipher,
    string UserCode,
    string VerificationUrl,
    DateTimeOffset ExpiresAt,
    int PollSeconds,
    DateTimeOffset NextPollAt,
    string? Outcome = null,
    string? KeyCipher = null,
    string? Prefix = null,
    string? OrganizationName = null,
    string? LeftOrganization = null,
    decimal? LeftUnspent = null);
