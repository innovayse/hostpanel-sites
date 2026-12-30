namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>What a grant stands at after credits were asked back.</summary>
/// <param name="Refunded">Everything taken back of the grant so far.</param>
/// <param name="Remaining">The credits the client has left.</param>
internal sealed record PanelRefund(decimal Refunded, decimal Remaining);
