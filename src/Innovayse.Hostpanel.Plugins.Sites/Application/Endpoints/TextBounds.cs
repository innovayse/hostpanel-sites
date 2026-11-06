using System.Globalization;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>Bounds a text without cutting a character in two.</summary>
internal static class TextBounds
{
    /// <summary>
    /// Cuts a text to at most a number of UTF-16 units, always between two whole characters. A cut inside an emoji or a
    /// combined letter would leave half a surrogate pair, which is not valid text: it can fail the serializer of a reply or
    /// of the request to the model after the work before it was done.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="max">The most UTF-16 units to keep.</param>
    /// <returns>The text itself when it fits, otherwise its longest whole-character prefix within the bound.</returns>
    public static string Cut(string value, int max)
    {
        if (value.Length <= max)
        {
            return value;
        }

        var kept = new StringBuilder();
        var elements = StringInfo.GetTextElementEnumerator(value);
        while (elements.MoveNext())
        {
            var element = (string)elements.Current;
            if (kept.Length + element.Length > max)
            {
                break;
            }

            kept.Append(element);
        }

        return kept.ToString();
    }
}
