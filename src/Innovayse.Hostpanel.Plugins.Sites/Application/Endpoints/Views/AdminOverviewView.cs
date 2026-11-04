namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The admin overview: keys only as "configured".</summary>
/// <param name="Connection">The connection check, or null when the check gave no detail.</param>
/// <param name="SitesApi">The innovayse-sites address.</param>
/// <param name="AiApi">The innovayse-ai address.</param>
/// <param name="Keys">That both keys are configured.</param>
/// <param name="Products">The bound product ids.</param>
/// <param name="Version">The plugin version.</param>
internal sealed record AdminOverviewView(string? Connection, string SitesApi, string AiApi, string Keys, string Products, string Version);
