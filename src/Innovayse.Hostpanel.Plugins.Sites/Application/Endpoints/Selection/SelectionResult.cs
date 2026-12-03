using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;

/// <summary>A selection claim checked against the version on the preview.</summary>
/// <param name="Check">The verdict.</param>
/// <param name="Version">The number of the version on the preview the claim was checked against; null when it was not found.</param>
/// <param name="Known">The claimed elements the version holds, in the claim's order, as the site service wrote them.</param>
internal sealed record SelectionResult(SelectionCheck Check, int? Version, IReadOnlyList<ElementInfo> Known);
