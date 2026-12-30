namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One client's balance in the admin table.</summary>
/// <param name="Client">The client's name, or its number or short reference.</param>
/// <param name="Granted">The credits granted.</param>
/// <param name="Spent">The credits used.</param>
/// <param name="Remaining">The credits left.</param>
/// <param name="LastUsedAt">When the client last used credits, or null.</param>
internal sealed record ClientBalanceView(string Client, string Granted, string Spent, string Remaining, DateTimeOffset? LastUsedAt);
