namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of setting a site's edit scope.</summary>
/// <param name="BaseVersion">The version the selection was made on.</param>
/// <param name="Paths">The selected element ids.</param>
internal sealed record EditScopeBody(int BaseVersion, IReadOnlyList<string> Paths);
