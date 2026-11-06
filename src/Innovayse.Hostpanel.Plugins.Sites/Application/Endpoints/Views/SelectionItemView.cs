namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A selected element as the composer shows it; the label comes from the plugin's lookup, never from the frame.</summary>
/// <param name="Id">The element id.</param>
/// <param name="Label">What the chip reads.</param>
internal sealed record SelectionItemView(string Id, string Label);
