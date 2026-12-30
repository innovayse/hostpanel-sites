namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>
/// A client's AI credits and the packs they can buy. The view places of <c>pack1</c> to <c>pack6</c> are fixed, because a
/// view document cannot repeat a block over a list.
/// </summary>
/// <param name="Available">Whether the AI can be used and credits bought: the panel is connected and the balance could be read.</param>
/// <param name="Unavailable">The opposite of <paramref name="Available"/>, for the view's conditions.</param>
/// <param name="Empty">Whether the client has no credits left.</param>
/// <param name="Balance">The whole credits left, or empty.</param>
/// <param name="Pack1">First pack.</param>
/// <param name="Pack2">Second pack.</param>
/// <param name="Pack3">Third pack.</param>
/// <param name="Pack4">Fourth pack.</param>
/// <param name="Pack5">Fifth pack.</param>
/// <param name="Pack6">Sixth pack.</param>
internal sealed record CreditsView(
    bool Available,
    bool Unavailable,
    bool Empty,
    string Balance,
    BuyablePackView Pack1,
    BuyablePackView Pack2,
    BuyablePackView Pack3,
    BuyablePackView Pack4,
    BuyablePackView Pack5,
    BuyablePackView Pack6)
{
    /// <summary>The most packs a client is offered: the places the view holds.</summary>
    public const int MaxPacks = 6;
}
