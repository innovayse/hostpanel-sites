using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// Looks a browser's claimed selection up against the version on the preview. Used for the chips and again for the turn, so
/// a claim is never trusted at either step: a stale release and an unknown id go no further than this class.
/// </summary>
internal sealed class SelectionRoutes
{
    /// <summary>The longest text on a chip, in characters.</summary>
    private const int MaxLabelLength = 60;

    /// <summary>What separates a chip's kind from its content.</summary>
    private const string LabelSeparator = " — ";

    /// <summary>The kind innovayse-sites names an image.</summary>
    private const string ImageKind = "Image";

    /// <summary>The member of a body holding a selection.</summary>
    public const string SelectionMember = "selection";

    /// <summary>innovayse-sites.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _siteRoutes;

    /// <summary>Initializes a new instance of the <see cref="SelectionRoutes"/> class.</summary>
    /// <param name="sites">innovayse-sites.</param>
    /// <param name="siteRoutes">Reads the site behind the service.</param>
    public SelectionRoutes(ISitesApi sites, SiteRoutes siteRoutes)
    {
        _sites = sites;
        _siteRoutes = siteRoutes;
    }

    /// <summary>The labels of the elements a browser claims are selected.</summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The elements the version holds, or a problem.</returns>
    public async Task<PluginReply> ResolveAsync(RouteContext route, CancellationToken ct)
    {
        var (site, problem) = await _siteRoutes.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        if (route.Body() is not { } body || PreviewSelection.Parse(body) is not { } selection)
        {
            return route.Problem(HttpStatusCode.BadRequest, TextKeys.SelectionInvalid);
        }

        var (version, elements) = await ElementsOnPreviewAsync(site, selection.ReleaseId, ct);
        if (version is null)
        {
            return route.Problem(HttpStatusCode.Conflict, TextKeys.SelectionStale);
        }

        var byId = elements.ToDictionary(element => element.Id, StringComparer.Ordinal);
        return RouteContext.Ok(new SelectionView(
            selection.ReleaseId,
            selection.Ids
                .Where(byId.ContainsKey)
                .Select(id => new SelectionItemView(id, Label(byId[id], route.Language)))
                .ToList()));
    }

    /// <summary>The version on the preview and what it holds, only when a claimed release is really the one on the preview.</summary>
    /// <param name="site">The site, as read for this call.</param>
    /// <param name="releaseId">The claimed release.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The version number and its elements; a null version when the claim is stale.</returns>
    public async Task<(int? Version, IReadOnlyList<SelectableElementInfo> Elements)> ElementsOnPreviewAsync(SiteInfo site, string releaseId, CancellationToken ct)
    {
        if (site.LiveStageRelease != releaseId || await _sites.FindVersionByReleaseAsync(site.Id, releaseId, ct) is not { } version)
        {
            return (null, []);
        }

        return (version.Number, await _sites.GetVersionElementsAsync(site.Id, version.Number, ct));
    }

    /// <summary>What a chip reads: the element's kind and its own text, in the reader's language where it has one.</summary>
    /// <param name="element">The element, from the lookup.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The label.</returns>
    private static string Label(SelectableElementInfo element, string language)
    {
        var kind = Texts.Get(element.Kind == ImageKind ? TextKeys.SelectionImage : TextKeys.SelectionText, language);
        var texts = element.Texts ?? new Dictionary<string, string>();
        var content = texts.TryGetValue(language, out var own) ? own : texts.Values.FirstOrDefault() ?? (element.Kind == ImageKind ? null : element.Value);
        if (string.IsNullOrEmpty(content))
        {
            return kind;
        }

        return kind + LabelSeparator + (content.Length <= MaxLabelLength ? content : TextBounds.Cut(content, MaxLabelLength) + "…");
    }
}
