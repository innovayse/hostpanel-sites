namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>The credit balance of one client of the panel; all zeros for a client the AI service does not know.</summary>
/// <param name="OwnerRef">The client's owner reference.</param>
/// <param name="Granted">Every credit granted.</param>
/// <param name="Spent">The credits used.</param>
/// <param name="Held">The credits reserved by turns that run.</param>
/// <param name="Remaining">The credits left.</param>
/// <param name="LastUsedAt">When the client last used credits, or null.</param>
internal sealed record PanelClient(string OwnerRef, decimal Granted, decimal Spent, decimal Held, decimal Remaining, DateTimeOffset? LastUsedAt);
