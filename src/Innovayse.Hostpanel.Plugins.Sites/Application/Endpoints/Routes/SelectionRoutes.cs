using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The lookup behind the selection chips: the panel forwards what the preview's picker script claimed was selected, and the
/// answer names only the elements the release on the preview really has, labelled from the site service's copy of the version. The
/// claim is untrusted page script output; nothing of it is echoed but the ids that matched.
/// </summary>
internal sealed class SelectionRoutes
{
    /// <summary>The longest text of an element on its chip.</summary>
    public const int MaxLabelLength = 60;

    /// <summary>What separates a chip's kind from the element's text.</summary>
    private const string LabelSeparator = " — ";

    /// <summary>The kind the site service names an image.</summary>
    private const string ImageKind = "Image";

    /// <summary>The kind the site service names a whole section of a page.</summary>
    private const string SectionKind = "Section";

    /// <summary>Reads the site behind the service.</summary>
    private readonly SiteRoutes _sites;

    /// <summary>Checks claims against the release on the preview.</summary>
    private readonly SelectionResolver _resolver;

    /// <summary>Initializes a new instance of the <see cref="SelectionRoutes"/> class.</summary>
    /// <param name="sites">Reads the site behind the service.</param>
    /// <param name="resolver">Checks claims against the release on the preview.</param>
    public SelectionRoutes(SiteRoutes sites, SelectionResolver resolver)
    {
        _sites = sites;
        _resolver = resolver;
    }

    /// <summary>
    /// Looks a claim up. A malformed claim is 400; a release no longer on the preview is 409, so the panel clears the chips;
    /// ids the release does not have are left out of the answer.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>{ items: [{ id, label }] }</c>, or a problem.</returns>
    public async Task<PluginReply> LookupAsync(RouteContext route, CancellationToken ct)
    {
        if (route.Body() is not { } body || !SelectionClaim.TryParse(body, out var claim) || claim is null)
        {
            return route.Problem(HttpStatusCode.BadRequest, TextKeys.SelectionBad, SelectionClaim.MaxIds);
        }

        var (site, problem) = await _sites.SiteAsync(route, ct);
        if (problem is not null || site is null)
        {
            return problem ?? route.Problem(HttpStatusCode.NotFound, "site.notFound");
        }

        var result = await _resolver.ResolveAsync(site, claim, ct);
        return result.Check switch
        {
            SelectionCheck.Stale => route.Problem(HttpStatusCode.Conflict, TextKeys.SelectionStale),
            SelectionCheck.Unavailable => route.Problem(HttpStatusCode.ServiceUnavailable, TextKeys.SelectionUnavailable),
            _ => RouteContext.Ok(new SelectionView([.. result.Known.Select(element => Item(element, route.Language))])),
        };
    }

    /// <summary>
    /// A chip of an element: its id, and its kind and own text as the site service wrote them, in the reader's language where
    /// the element has one. An image shows its alternative text, never its address, and a section its heading, never its block's key.
    /// </summary>
    /// <param name="element">The element, from the site service.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The chip.</returns>
    internal static SelectionItemView Item(ElementInfo element, string language)
    {
        var key = element.Kind switch
        {
            ImageKind => TextKeys.SelectionImage,
            SectionKind => TextKeys.SelectionSection,
            _ => TextKeys.SelectionText,
        };
        var kind = Texts.Get(key, language);
        var texts = element.Texts ?? new Dictionary<string, string>();
        var content = texts.TryGetValue(language, out var own) ? own : texts.Values.FirstOrDefault() ?? (key == TextKeys.SelectionText ? element.Value : null);
        var text = Label(content, string.Empty);
        return new SelectionItemView(element.Id, text.Length == 0 ? kind : kind + LabelSeparator + text);
    }

    /// <summary>A label safe to show: control and format characters dropped, whitespace collapsed, at most <see cref="MaxLabelLength"/>.</summary>
    /// <param name="label">The element's own text.</param>
    /// <param name="fallback">What to show when nothing is left.</param>
    /// <returns>The label.</returns>
    internal static string Label(string? label, string fallback)
    {
        var text = new StringBuilder(Math.Min(label?.Length ?? 0, MaxLabelLength));
        var space = false;
        foreach (var character in label ?? string.Empty)
        {
            if (char.IsWhiteSpace(character))
            {
                space = text.Length > 0;
                continue;
            }

            if (char.IsControl(character) || char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format)
            {
                continue;
            }

            if (space)
            {
                text.Append(' ');
                space = false;
            }

            if (text.Length >= MaxLabelLength)
            {
                break;
            }

            text.Append(character);
        }

        return text.Length == 0 ? fallback : text.ToString();
    }
}
