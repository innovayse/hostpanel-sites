using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// Writes a <see cref="SiteState"/> by name and reads it by name or by number. A number is a record written before
/// the states were numbered from 1, when <c>0</c> meant <see cref="SiteState.Creating"/> and <c>1</c>
/// <see cref="SiteState.Ready"/>; it is read with that numbering. Anything else does not read, so the record is
/// treated as missing.
/// </summary>
internal sealed class SiteStateJsonConverter : JsonConverter<SiteState>
{
    /// <summary>The stored number that meant <see cref="SiteState.Creating"/> before the renumbering.</summary>
    private const int LegacyCreating = 0;

    /// <summary>The stored number that meant <see cref="SiteState.Ready"/> before the renumbering.</summary>
    private const int LegacyReady = 1;

    /// <inheritdoc />
    public override SiteState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String
            && Enum.TryParse<SiteState>(reader.GetString(), ignoreCase: false, out var named)
            && Enum.IsDefined(named)
            && !int.TryParse(reader.GetString(), out _))
        {
            return named;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number))
        {
            return number switch
            {
                LegacyCreating => SiteState.Creating,
                LegacyReady => SiteState.Ready,
                _ => throw new JsonException($"Stored site state {number} is not known."),
            };
        }

        throw new JsonException("Stored site state does not read.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, SiteState value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
