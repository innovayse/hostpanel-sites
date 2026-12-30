namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>The owner's account of the AI service as the panel key reads it.</summary>
/// <param name="OrganizationName">The organization.</param>
/// <param name="OwnerRefPrefix">The prefix of this panel's owner references.</param>
/// <param name="Balance">The credits the owner's organization can still spend.</param>
/// <param name="SoldUnspent">The credits granted to clients and not used yet.</param>
/// <param name="UsedThisMonth">The credits used this month.</param>
/// <param name="AddCreditsUrl">The page of the AI service where the owner buys credits.</param>
internal sealed record PanelAccount(
    string OrganizationName,
    string OwnerRefPrefix,
    decimal Balance,
    decimal SoldUnspent,
    decimal UsedThisMonth,
    string AddCreditsUrl);
