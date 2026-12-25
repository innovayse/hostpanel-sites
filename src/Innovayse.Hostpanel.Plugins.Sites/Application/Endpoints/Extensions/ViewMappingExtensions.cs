using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;

/// <summary>Maps what the site service answers to what the routes show: only the fields a reader needs.</summary>
internal static class ViewMappingExtensions
{
    /// <summary>The site as the client sees it: no host, user, key, site id or owner.</summary>
    /// <param name="site">The site.</param>
    /// <param name="statusText">Its status in the reader's language.</param>
    /// <param name="prodUrl">The live address, or null.</param>
    /// <param name="nameservers">The name servers.</param>
    /// <param name="message">The sentence a form shows after it changed the site, or null.</param>
    /// <returns>The view.</returns>
    public static SiteView ToView(
        this SiteInfo site, string statusText, string? prodUrl, IReadOnlyList<NameserverView> nameservers, string? message) =>
        new(
            HasSite: true,
            Status: site.Status,
            StatusText: statusText,
            Name: site.DisplayName,
            ProdUrl: prodUrl,
            Domain: site.Prod?.Domain,
            Nameservers: nameservers,
            LastVersion: site.LastVersionNumber,
            LivePreview: site.LivePreviewRelease is not null,
            LiveProd: site.LiveProdRelease is not null,
            Message: message);

    /// <summary>A version as the client sees it.</summary>
    /// <param name="version">The version.</param>
    /// <param name="status">Where it runs, or its build status, in the reader's language.</param>
    /// <param name="checks">How many of its checks passed, in the reader's language, or null.</param>
    /// <returns>The view.</returns>
    public static VersionView ToView(this VersionInfo version, string status, string? checks) =>
        new(version.Number, version.Message, status, version.CreatedAt, checks);

    /// <summary>A version for the admin service panel.</summary>
    /// <param name="version">The version.</param>
    /// <param name="status">Its check and build status in the reader's language.</param>
    /// <returns>The view.</returns>
    public static AdminVersionView ToAdminView(this VersionInfo version, string status) =>
        new(version.Number, status, version.CreatedAt);

    /// <summary>A configured name server as a table row.</summary>
    /// <param name="nameservers">The name servers.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<NameserverView> ToViews(this IEnumerable<string> nameservers) =>
        nameservers.Select(server => new NameserverView(server)).ToList();
}
