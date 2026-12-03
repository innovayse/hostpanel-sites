namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>PUT sites/{id}/edit-scope</c>.</summary>
/// <param name="BaseVersion">The version the selection was made on.</param>
/// <param name="Paths">The selected element ids, each one checked against that version.</param>
internal sealed record EditScopeBody(int BaseVersion, IReadOnlyList<string> Paths);
