namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A field of a version a customer may select, as innovayse-sites reads it from that version's commit.</summary>
/// <param name="Id">Its path in the site definition.</param>
/// <param name="Kind"><c>Text</c> or <c>Image</c>.</param>
/// <param name="Value">An image's address or a plain string; null for translatable text.</param>
/// <param name="Texts">The text by locale: the field's own or an image's alternative text.</param>
internal sealed record SelectableElementInfo(string Id, string Kind, string? Value, IReadOnlyDictionary<string, string>? Texts);
