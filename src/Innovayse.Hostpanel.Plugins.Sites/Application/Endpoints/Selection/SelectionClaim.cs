using System.Text.Json;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;

/// <summary>
/// The elements a reader selected on the preview, as the panel forwards them: <c>{ "releaseId", "ids" }</c>. Every member
/// comes from script running in the preview frame, so the claim is untrusted: <see cref="TryParse"/> accepts only the
/// exact shape, ids of a fixed pattern and a bounded count, and the plugin then checks the claim against the site
/// service's copy of the version on the preview (<see cref="SelectionResolver"/>). No text is ever taken from it.
/// </summary>
internal sealed partial class SelectionClaim
{
    /// <summary>The longest element id, as the host and the site service also enforce.</summary>
    public const int MaxIdLength = 128;

    /// <summary>The most elements in one selection, as the host and the site service also enforce.</summary>
    public const int MaxIds = 20;

    /// <summary>The longest release id.</summary>
    public const int MaxReleaseLength = 128;

    /// <summary>The body member of the release.</summary>
    private const string ReleaseMember = "releaseId";

    /// <summary>The body member of the ids.</summary>
    private const string IdsMember = "ids";

    /// <summary>Initializes a new instance of the <see cref="SelectionClaim"/> class.</summary>
    /// <param name="releaseId">The release the elements were selected on.</param>
    /// <param name="ids">The distinct element ids, in the order given.</param>
    private SelectionClaim(string releaseId, IReadOnlyList<string> ids)
    {
        ReleaseId = releaseId;
        Ids = ids;
    }

    /// <summary>Gets the release the elements were selected on.</summary>
    public string ReleaseId { get; }

    /// <summary>Gets the distinct element ids, in the order given.</summary>
    public IReadOnlyList<string> Ids { get; }

    /// <summary>
    /// Whether a string is an element id as the site service writes one: a dotted path of a lower-case name and up to 15 names
    /// or indexes of ASCII letters and digits, at most <see cref="MaxIdLength"/> characters.
    /// </summary>
    /// <param name="id">The candidate.</param>
    /// <returns>True for a well-formed id.</returns>
    public static bool IsElementId(string? id) => id is { Length: > 0 and <= MaxIdLength } && ElementIdPattern().IsMatch(id);

    /// <summary>Whether a string is a release id: ASCII letters, digits, dots, dashes and underscores, at most <see cref="MaxReleaseLength"/>.</summary>
    /// <param name="releaseId">The candidate.</param>
    /// <returns>True for a well-formed release id.</returns>
    public static bool IsReleaseId(string? releaseId) =>
        releaseId is { Length: > 0 and <= MaxReleaseLength } && ReleaseIdPattern().IsMatch(releaseId);

    /// <summary>
    /// Reads a claim from a JSON value. Exactly the two members, a well-formed release, 1 to <see cref="MaxIds"/> well-formed
    /// ids with no repeats; anything else, including an extra or repeated member, is refused.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="claim">The claim, when well-formed.</param>
    /// <returns>True when the value is a well-formed claim.</returns>
    public static bool TryParse(JsonElement value, out SelectionClaim? claim)
    {
        claim = null;
        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        string? releaseId = null;
        JsonElement? ids = null;
        foreach (var member in value.EnumerateObject())
        {
            switch (member.Name)
            {
                case ReleaseMember when releaseId is null && member.Value.ValueKind == JsonValueKind.String:
                    releaseId = member.Value.GetString();
                    break;
                case IdsMember when ids is null && member.Value.ValueKind == JsonValueKind.Array:
                    ids = member.Value;
                    break;
                default:
                    return false;
            }
        }

        if (!IsReleaseId(releaseId) || ids is not { } array)
        {
            return false;
        }

        var count = array.GetArrayLength();
        if (count is 0 or > MaxIds)
        {
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>(count);
        foreach (var item in array.EnumerateArray())
        {
            var id = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (!IsElementId(id) || !seen.Add(id!))
            {
                return false;
            }

            list.Add(id!);
        }

        claim = new SelectionClaim(releaseId!, list);
        return true;
    }

    /// <summary>A dotted path of names and indexes; nothing after it, not even a newline.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A[a-z][A-Za-z0-9]*(?:\.[A-Za-z0-9]+){0,15}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ElementIdPattern();

    /// <summary>ASCII letters, digits, dots, dashes and underscores.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A[A-Za-z0-9._-]+\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ReleaseIdPattern();
}
