namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One credit pack in the admin table.</summary>
/// <param name="Key">The pack's key.</param>
/// <param name="Name">The name.</param>
/// <param name="Credits">The credits, digits grouped for the reader, or empty when the plugin does not know them.</param>
/// <param name="Price">The price.</param>
/// <param name="State">Whether clients can buy it, in the reader's language.</param>
internal sealed record PackRowView(string Key, string Name, string Credits, MoneyView Price, string State);
