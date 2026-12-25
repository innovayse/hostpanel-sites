namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The client's dashboard card.</summary>
/// <param name="Sites">How many of the client's live services have a site.</param>
/// <param name="AiAccount">Whether the client's AI account is connected, in the reader's language.</param>
internal sealed record DashboardView(int Sites, string AiAccount);
