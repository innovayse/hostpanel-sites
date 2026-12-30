namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The owner's balance on the admin overview; empty values while not connected or not readable.</summary>
/// <param name="Balance">The credits the owner can still spend.</param>
/// <param name="SoldUnspent">The credits clients hold and have not used.</param>
/// <param name="UsedThisMonth">The credits used this month.</param>
/// <param name="AddCreditsUrl">Where the owner buys credits.</param>
/// <param name="Low">Whether the balance is below the owner's threshold.</param>
/// <param name="Short">Whether the balance does not cover the credits clients hold.</param>
/// <param name="Refused">Whether the AI service refuses the panel's key.</param>
/// <param name="Unreadable">Whether the balance could not be read for another reason.</param>
internal sealed record AccountView(
    string Balance,
    string SoldUnspent,
    string UsedThisMonth,
    string AddCreditsUrl,
    bool Low,
    bool Short,
    bool Refused,
    bool Unreadable);
