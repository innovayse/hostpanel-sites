using System.Globalization;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

/// <summary>The sentence of a pack on a client's card: its name once, the credits only when the name does not say them, and the price.</summary>
internal static partial class PackText
{
    /// <summary>Writes the sentence.</summary>
    /// <param name="language">The call's two-letter language.</param>
    /// <param name="name">The name the owner gave the pack.</param>
    /// <param name="credits">The credits of the pack.</param>
    /// <param name="price">The price the client pays.</param>
    /// <param name="currency">The currency code of the price.</param>
    /// <returns>The sentence, with grouped digits.</returns>
    public static string Of(string? language, string name, int credits, decimal price, string currency)
    {
        var numbers = CreditNumbers.Of(language);
        var amount = price.ToString("#,0.##", numbers);
        return NameSays(name, credits)
            ? $"{name}, {amount} {currency}"
            : Texts.Get(TextKeys.CreditsPack, language, name, credits.ToString("#,0", numbers), amount, currency);
    }

    /// <summary>Whether the name already states the number of credits, however its digits are grouped.</summary>
    /// <param name="name">The name.</param>
    /// <param name="credits">The credits.</param>
    /// <returns><see langword="true"/> when the number stands in the name on its own.</returns>
    private static bool NameSays(string name, int credits)
    {
        var plain = GroupSeparator().Replace(name, string.Empty);
        return Numbers().Matches(plain).Any(match => match.Value == credits.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A separator between groups of three digits.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"(?<=\d)[\s,.'](?=\d{3}(?!\d))")]
    private static partial Regex GroupSeparator();

    /// <summary>A run of digits.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\d+")]
    private static partial Regex Numbers();
}
