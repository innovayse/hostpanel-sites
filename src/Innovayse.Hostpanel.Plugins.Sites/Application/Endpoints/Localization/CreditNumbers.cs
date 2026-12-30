using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

/// <summary>Numbers as the plugin's cards and tiles write them: digits grouped in threes, the way each language does.</summary>
internal static class CreditNumbers
{
    /// <summary>The number separators of a language, set here so that they do not depend on the server's culture data.</summary>
    /// <param name="language">The two-letter language.</param>
    /// <returns>A comma and a point for English and any language the plugin does not speak; a no-break space and a comma for Russian and Armenian.</returns>
    public static NumberFormatInfo Of(string? language)
    {
        var numbers = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
        if (language is "ru" or "hy")
        {
            numbers.NumberGroupSeparator = "\u00a0";
            numbers.NumberDecimalSeparator = ",";
        }

        return numbers;
    }

    /// <summary>Whole credits as text; a part of a credit is not counted.</summary>
    /// <param name="credits">The credits.</param>
    /// <param name="language">The two-letter language.</param>
    /// <returns>The grouped digits.</returns>
    public static string Whole(decimal credits, string? language) => Math.Floor(credits).ToString("#,0", Of(language));

    /// <summary>Credits as text with up to two decimals, for the table that accounts for every part of a credit.</summary>
    /// <param name="credits">The credits.</param>
    /// <param name="language">The two-letter language.</param>
    /// <returns>The grouped digits.</returns>
    public static string Exact(decimal credits, string? language) => credits.ToString("#,0.##", Of(language));
}
