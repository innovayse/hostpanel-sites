namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>One purchase of credits, as the AI service answers it.</summary>
/// <param name="ExternalRef">The invoice reference the purchase is keyed by.</param>
/// <param name="Granted">Credits added by the purchase.</param>
/// <param name="Spent">Credits used from it.</param>
/// <param name="Unspent">Credits left in it.</param>
/// <param name="Refunded">Credits taken back from it.</param>
/// <param name="IsRefunded">Whether it was refunded in full.</param>
internal sealed record GrantInfo(
    string ExternalRef, decimal Granted, decimal Spent, decimal Unspent, decimal Refunded, bool IsRefunded);
