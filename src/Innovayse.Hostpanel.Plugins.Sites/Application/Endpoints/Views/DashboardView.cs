namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The client's dashboard card.</summary>
/// <param name="Sites">How many of the client's live services have a site.</param>
/// <param name="Credits">The client's AI credits, or a word saying they cannot be read now.</param>
internal sealed record DashboardView(int Sites, string Credits);
