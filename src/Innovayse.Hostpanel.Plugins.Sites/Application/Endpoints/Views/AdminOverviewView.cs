namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The admin overview: short values for the tiles. Which hosting products a site is built on is the operator's binding in the host, so it is not listed here.</summary>
/// <param name="Status">The one-word connection status ("Connected" or "Not connected"), in the admin's language.</param>
/// <param name="Connected">Whether both services answer; keys are part of the status and never shown.</param>
/// <param name="Problem">What to fix when not connected, in the admin's language; empty when connected.</param>
/// <param name="Version">The plugin's semantic version, without build metadata.</param>
/// <param name="AiAccountUrlMissing">Whether no AI account address is set, so clients get no link to create a key or buy credits.</param>
internal sealed record AdminOverviewView(
    string Status,
    bool Connected,
    string Problem,
    string Version,
    bool AiAccountUrlMissing);
