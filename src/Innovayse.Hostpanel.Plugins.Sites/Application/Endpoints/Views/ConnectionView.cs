namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The owner's connection to the AI service, for the admin overview. It never carries the key or the device code.</summary>
/// <param name="State">One of <see cref="Panel.ConnectionStates"/>.</param>
/// <param name="StatusText">
/// The state in the reader's language, short enough for a badge: a conflict reads as not connected and the view explains it.
/// </param>
/// <param name="Connected">Whether the panel is connected.</param>
/// <param name="Organization">The connected organization, or empty.</param>
/// <param name="UserCode">The code to approve while a session waits, or empty.</param>
/// <param name="VerificationUrl">Where to approve it, or empty.</param>
/// <param name="PreviousOrganization">The organization a waiting switch would leave, or empty when there is none or its name is unknown.</param>
/// <param name="UnusedCredits">
/// The credits clients still hold at that organization, or empty when no switch waits or they could not be read.
/// </param>
/// <param name="SitesPrefix">The reference prefix the sites here were made under, while an account was refused over it; else empty.</param>
internal sealed record ConnectionView(
    string State,
    string StatusText,
    bool Connected,
    string Organization,
    string UserCode,
    string VerificationUrl,
    string PreviousOrganization,
    string UnusedCredits,
    string SitesPrefix);
