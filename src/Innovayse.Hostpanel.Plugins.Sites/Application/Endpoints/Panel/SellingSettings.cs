namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>What the owner set for selling credits, kept in the plugin-wide store; the packs are offers of the host's catalogue.</summary>
/// <param name="WelcomeCredits">The credits a new client is given; 0 for none.</param>
/// <param name="LowBalance">The owner is warned when the balance of the AI account falls below this; 0 never warns.</param>
internal sealed record SellingSettings(int WelcomeCredits, int LowBalance)
{
    /// <summary>The settings before the owner saved any.</summary>
    public static SellingSettings None { get; } = new(0, 0);
}
