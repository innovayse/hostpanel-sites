namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The admin overview: short values for the tiles, and the AI credits products in a table. Which hosting products a site is built on is the operator's binding in the host, so it is not listed here.</summary>
/// <param name="Status">The one-word connection status ("Connected" or "Not connected"), in the admin's language.</param>
/// <param name="Connected">Whether both services answer and take their keys; keys are part of the status and never shown.</param>
/// <param name="Problem">What to fix when not connected, in the admin's language; empty when connected.</param>
/// <param name="Version">The plugin's semantic version, without build metadata.</param>
/// <param name="CreditsPacks">How many AI credits products the plugin sells.</param>
/// <param name="Products">The AI credits products, one row each.</param>
/// <param name="OrderUrlMissing">Whether credits products are sold but no order page address is set, so clients get no link to order them.</param>
internal sealed record AdminOverviewView(
    string Status,
    bool Connected,
    string Problem,
    string Version,
    int CreditsPacks,
    IReadOnlyList<AdminProductView> Products,
    bool OrderUrlMissing);
