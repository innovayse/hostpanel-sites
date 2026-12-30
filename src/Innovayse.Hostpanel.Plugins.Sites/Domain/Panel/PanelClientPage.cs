namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>A page of the panel's client balances, in the shape the AI service answers with.</summary>
/// <param name="Items">The clients of this page.</param>
/// <param name="Total">The number of clients on every page together.</param>
internal sealed record PanelClientPage(IReadOnlyList<PanelClient> Items, int Total);
