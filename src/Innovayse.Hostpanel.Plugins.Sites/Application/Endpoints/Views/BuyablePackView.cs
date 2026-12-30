namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One pack a client can buy, in one of the fixed places of the credits view.</summary>
/// <param name="Show">Whether the place holds a pack.</param>
/// <param name="Text">The pack's name, credits and price.</param>
/// <param name="Path">The client portal path of its checkout.</param>
internal sealed record BuyablePackView(bool Show, string Text, string Path)
{
    /// <summary>A place without a pack.</summary>
    public static BuyablePackView Empty { get; } = new(false, string.Empty, string.Empty);
}
