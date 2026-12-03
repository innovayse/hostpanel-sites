namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The answer of the selection lookup: the claimed elements the release on the preview really has.</summary>
/// <param name="Items">The elements, in the claim's order; an id the release does not have is left out.</param>
internal sealed record SelectionView(IReadOnlyList<SelectionItemView> Items);

/// <summary>One selected element as its chip reads it.</summary>
/// <param name="Id">The element id.</param>
/// <param name="Label">The chip's text, from the site service's copy of the version, never from the frame.</param>
internal sealed record SelectionItemView(string Id, string Label);
