using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;

/// <summary>
/// Checks a selection claim on the server against the version on the preview now. The claim's release must be the release
/// on the preview (the panel's own check is a courtesy), and each id must be a field of the version behind it, as the site
/// service reads it from that version's commit. Labels and contents come only from there, never from the claim.
/// </summary>
internal sealed class SelectionResolver
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SelectionResolver"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="logger">Logger.</param>
    public SelectionResolver(ISitesApi sites, ILogger logger)
    {
        _sites = sites;
        _logger = logger;
    }

    /// <summary>Checks a claim against the version on the site's preview.</summary>
    /// <param name="site">The site, as just read from the site service.</param>
    /// <param name="claim">The well-formed claim.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict, the version and the known elements.</returns>
    public async Task<SelectionResult> ResolveAsync(SiteInfo site, SelectionClaim claim, CancellationToken ct)
    {
        if (site.LivePreviewRelease is not { } onPreview || !string.Equals(onPreview, claim.ReleaseId, StringComparison.Ordinal))
        {
            return new SelectionResult(SelectionCheck.Stale, null, []);
        }

        IReadOnlyList<ElementInfo>? elements;
        int number;
        try
        {
            if (await _sites.FindVersionByReleaseAsync(site.Id, onPreview, ct) is not { } version)
            {
                return new SelectionResult(SelectionCheck.Stale, null, []);
            }

            number = version.Number;
            elements = await _sites.ListElementsAsync(site.Id, number, ct);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The elements on the preview of site {SiteId} could not be read: {Code} {Status} from {Origin}", site.Id, ex.Code, ex.Status, ex.Origin);
            return new SelectionResult(SelectionCheck.Unavailable, null, []);
        }

        if (elements is null)
        {
            return new SelectionResult(SelectionCheck.Stale, null, []);
        }

        var byId = new Dictionary<string, ElementInfo>(StringComparer.Ordinal);
        foreach (var element in elements.Where(element => SelectionClaim.IsElementId(element.Id)))
        {
            byId.TryAdd(element.Id, element);
        }

        var known = claim.Ids.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
        return new SelectionResult(known.Count == claim.Ids.Count ? SelectionCheck.Valid : SelectionCheck.Unknown, number, known);
    }
}
