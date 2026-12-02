namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The admin overview: short values for the tiles, and the products the plugin is bound to in a table.</summary>
/// <param name="Status">The one-word connection status ("Connected" or "Not connected"), in the admin's language.</param>
/// <param name="Connected">Whether both services answer and take their keys; keys are part of the status and never shown.</param>
/// <param name="Problem">What to fix when not connected, in the admin's language; empty when connected.</param>
/// <param name="Version">The plugin's semantic version, without build metadata.</param>
/// <param name="HostingProducts">How many hosting products the plugin builds sites for.</param>
/// <param name="CreditsPacks">How many AI credits products the plugin sells.</param>
/// <param name="Products">The bound products, one row each.</param>
internal sealed record AdminOverviewView(
    string Status,
    bool Connected,
    string Problem,
    string Version,
    int HostingProducts,
    int CreditsPacks,
    IReadOnlyList<AdminProductView> Products);
