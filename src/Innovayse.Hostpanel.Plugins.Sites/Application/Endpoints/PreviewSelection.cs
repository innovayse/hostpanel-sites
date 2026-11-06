using System.Text.Json;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>
/// A selection as a browser claims it: a release and element ids. Nothing in it is believed. The form is checked here and
/// each id is then looked up in the plugin's own copy of that release; only what the lookup returns is ever used.
/// </summary>
/// <param name="ReleaseId">The release the selection was made on.</param>
/// <param name="Ids">The element ids, without repeats.</param>
internal sealed partial record PreviewSelection(string ReleaseId, IReadOnlyList<string> Ids)
{
    /// <summary>The most elements one selection may name; the host and innovayse-sites hold the same bound.</summary>
    public const int MaxIds = 20;

    /// <summary>The longest element id, in characters.</summary>
    private const int MaxIdLength = 128;

    /// <summary>The longest release id, in characters.</summary>
    private const int MaxReleaseLength = 64;

    /// <summary>The member holding the release.</summary>
    private const string ReleaseMember = "releaseId";

    /// <summary>The member holding the ids.</summary>
    private const string IdsMember = "ids";

    /// <summary>Reads a selection; a body of any other shape is refused whole.</summary>
    /// <param name="value">The value claimed to be a selection.</param>
    /// <returns>The selection, or null when its form is wrong.</returns>
    public static PreviewSelection? Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object
            || value.EnumerateObject().Count() != 2
            || !value.TryGetProperty(ReleaseMember, out var release)
            || release.ValueKind != JsonValueKind.String
            || release.GetString() is not { Length: > 0 and <= MaxReleaseLength } releaseId
            || !ReleasePattern().IsMatch(releaseId)
            || !value.TryGetProperty(IdsMember, out var ids)
            || ids.ValueKind != JsonValueKind.Array
            || ids.GetArrayLength() is 0 or > MaxIds)
        {
            return null;
        }

        var read = new List<string>();
        foreach (var id in ids.EnumerateArray())
        {
            if (id.ValueKind != JsonValueKind.String || id.GetString() is not { Length: > 0 and <= MaxIdLength } text || !IdPattern().IsMatch(text))
            {
                return null;
            }

            read.Add(text);
        }

        return new PreviewSelection(releaseId, read.Distinct(StringComparer.Ordinal).ToList());
    }

    /// <summary>A release id; nothing after it, not even a newline.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReleasePattern();

    /// <summary>A dotted path of names and indexes; nothing after it, not even a newline.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A[a-z][A-Za-z0-9]*(?:\.[A-Za-z0-9]+){0,15}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
