using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

/// <summary>Where the two environments of a site live in the client's hosting account, and what the host is told to call them.</summary>
internal static class HostingLayout
{
    /// <summary>The document root of the live site, relative to the account's home; the deployer switches <c>current</c> to a new release.</summary>
    public const string LiveRoot = "sites/live/current/public";

    /// <summary>The document root of the private preview, relative to the account's home.</summary>
    public const string PreviewRoot = "sites/preview/current/public";

    /// <summary>The rule the host applies to a database label: a lowercase letter, then at most 14 lowercase letters or digits.</summary>
    public const string DatabaseLabelPattern = "^[a-z][a-z0-9]{0,14}$";

    /// <summary>The label the host shows next to the live site's database.</summary>
    public const string LiveDatabaseLabel = "live";

    /// <summary>The label the host shows next to the preview's database.</summary>
    public const string PreviewDatabaseLabel = "preview";

    /// <summary>The label the host shows next to the deploy key.</summary>
    public const string KeyLabel = "AI site deploy";

    /// <summary>The first label of the preview's host name.</summary>
    private const string PreviewPrefix = "preview.";

    /// <summary>The label the host names the stage website with (and declares in the manifest's <c>frameSubdomains</c>).</summary>
    private const string StageLabel = "stage";

    /// <summary>
    /// The host name the private stage website is served on. A domain one label under a shared zone the host reports gets the
    /// SDK's sibling name (<c>intera-stage.sites.example.net</c> for <c>intera.sites.example.net</c>), which the zone's wildcard
    /// DNS record and certificate cover; any other domain, and every domain on a host that reports no zone, keeps
    /// <c>preview.&lt;domain&gt;</c>, so the naming of ordinary domains does not change.
    /// </summary>
    /// <param name="domain">The account's domain.</param>
    /// <param name="sharedZones">The shared zones the host reports; empty when none.</param>
    /// <returns>The stage's host name.</returns>
    public static string PreviewDomain(string domain, IReadOnlyCollection<string> sharedZones)
    {
        if (sharedZones.Count == 0 || PluginCompanionHostnames.SharedZoneOf(domain, sharedZones) is null)
        {
            return PreviewPrefix + domain;
        }

        return PluginCompanionHostnames.For(domain, StageLabel, sharedZones) ?? PreviewPrefix + domain;
    }
}
