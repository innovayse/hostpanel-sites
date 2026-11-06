namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The answer to a selection: the elements of it this version really holds.</summary>
/// <param name="ReleaseId">The release they were looked up in.</param>
/// <param name="Items">The elements; an id the version does not hold is simply absent.</param>
internal sealed record SelectionView(string ReleaseId, IReadOnlyList<SelectionItemView> Items);
