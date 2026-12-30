namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>One grant of credits to a client.</summary>
/// <param name="Credits">The credits granted.</param>
/// <param name="Unspent">The part not used yet.</param>
/// <param name="Refunded">The part taken back.</param>
internal sealed record PanelGrant(decimal Credits, decimal Unspent, decimal Refunded);
