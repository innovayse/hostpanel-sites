namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A route of this plugin, named the way a view names one.</summary>
/// <param name="Method">The method, in lower case.</param>
/// <param name="Path">The declared template; the panel fills its parameters from the page.</param>
internal sealed record ChatRouteView(string Method, string Path);
