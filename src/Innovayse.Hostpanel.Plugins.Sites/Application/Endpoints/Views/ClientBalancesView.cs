namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The clients' balances: the first page the AI service lists.</summary>
/// <param name="Items">The rows.</param>
internal sealed record ClientBalancesView(IReadOnlyList<ClientBalanceView> Items);
