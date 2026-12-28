namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// A field of a version a customer may select on the preview, as the site service reads it from that version's own commit.
/// The preview's picker script reports the same id; the site service writes the rest from its own copy, never from the browser.
/// </summary>
/// <param name="Id">Its path in the site definition, also the element's <c>data-sid</c> on the preview.</param>
/// <param name="Kind"><c>Text</c>, <c>Image</c> or <c>Section</c>.</param>
/// <param name="Value">An image's address, a plain string or the key of a section's block; null for translatable text.</param>
/// <param name="Texts">The text by locale: the field's own an image's alternative text or a section's heading; null or empty when it has none.</param>
internal sealed record ElementInfo(string Id, string Kind, string? Value, IReadOnlyDictionary<string, string>? Texts);
