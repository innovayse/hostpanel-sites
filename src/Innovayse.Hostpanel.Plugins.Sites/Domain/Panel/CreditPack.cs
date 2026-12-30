using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>
/// What a credit pack is beyond its catalogue product: the number of credits, kept in the offer's metadata so that a paid
/// invoice line carries the number it was sold with, whatever the owner changed since.
/// </summary>
internal static class CreditPack
{
    /// <summary>The most credits one pack or gift may give.</summary>
    public const int MaxCredits = 100_000_000;

    /// <summary>The member of the metadata that holds the credits.</summary>
    private const string CreditsMember = "credits";

    /// <summary>The metadata of a pack.</summary>
    /// <param name="credits">The credits.</param>
    /// <returns>A JSON object.</returns>
    public static string Metadata(int credits) => JsonSerializer.Serialize(new Dictionary<string, int> { [CreditsMember] = credits });

    /// <summary>The credits a line's metadata names.</summary>
    /// <param name="metadata">The metadata, or null.</param>
    /// <returns>The credits, or null when the text does not name between 1 and <see cref="MaxCredits"/>.</returns>
    public static int? Credits(string? metadata)
    {
        if (metadata is null)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(metadata);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(CreditsMember, out var member)
                && member.ValueKind == JsonValueKind.Number
                && member.TryGetInt32(out var credits)
                && credits is > 0 and <= MaxCredits
                    ? credits
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
