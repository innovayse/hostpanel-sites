namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>One purchase of credits.</summary>
/// <param name="ExternalRef">The invoice reference.</param>
/// <param name="Granted">Credits added.</param>
/// <param name="Spent">Credits used.</param>
/// <param name="Unspent">Credits left.</param>
/// <param name="Refunded">Credits taken back.</param>
/// <param name="IsRefunded">Whether refunded in full.</param>
internal sealed record GrantInfo(string ExternalRef, decimal Granted, decimal Spent, decimal Unspent, decimal Refunded, bool IsRefunded);
