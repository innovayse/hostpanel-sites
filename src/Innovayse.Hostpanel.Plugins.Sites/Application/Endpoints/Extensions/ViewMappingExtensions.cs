using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Extensions;

/// <summary>Maps what innovayse-sites and innovayse-ai answer to what the routes show: only the fields a reader needs.</summary>
internal static class ViewMappingExtensions
{
    /// <summary>The site as the client sees it: no host, user, key, site id or owner.</summary>
    /// <param name="site">The site.</param>
    /// <param name="statusText">Its status in the reader's language.</param>
    /// <param name="stageUrl">The stage preview address, or null.</param>
    /// <param name="prodUrl">The live address, or null.</param>
    /// <param name="nameservers">The name servers.</param>
    /// <param name="message">The sentence a form shows after it changed the site, or null.</param>
    /// <returns>The view.</returns>
    public static SiteView ToView(
        this SiteInfo site, string statusText, string? stageUrl, string? prodUrl, IReadOnlyList<NameserverView> nameservers, string? message) =>
        new(
            HasSite: true,
            Status: site.Status,
            StatusText: statusText,
            Name: site.DisplayName,
            StageUrl: stageUrl,
            ProdUrl: prodUrl,
            Domain: site.Prod?.Domain,
            Nameservers: nameservers,
            LastVersion: site.LastVersionNumber,
            LiveStage: site.LiveStageRelease is not null,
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

    /// <summary>The caller's AI credits, whole and never below zero.</summary>
    /// <param name="credits">The credits.</param>
    /// <returns>The view.</returns>
    public static CreditsView ToView(this CreditsInfo credits) =>
        new(credits.WholeAvailable(), credits.Paused);

    /// <summary>The credits a reader sees: whole credits, never below zero.</summary>
    /// <param name="credits">The credits.</param>
    /// <returns>The whole credits available.</returns>
    public static decimal WholeAvailable(this CreditsInfo credits) => Math.Max(0m, Math.Floor(credits.Available));

    /// <summary>A configured name server as a table row.</summary>
    /// <param name="nameservers">The name servers.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<NameserverView> ToViews(this IEnumerable<string> nameservers) =>
        nameservers.Select(server => new NameserverView(server)).ToList();
}
