namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The client's dashboard card.</summary>
/// <param name="Available">Whole credits available, never below zero.</param>
/// <param name="Sites">How many of the client's live services have a site.</param>
internal sealed record DashboardView(decimal Available, int Sites);
