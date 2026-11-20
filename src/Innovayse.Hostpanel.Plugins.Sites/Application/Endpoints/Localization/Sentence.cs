namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

/// <summary>One sentence of <see cref="Texts"/> in the three languages the host speaks.</summary>
/// <param name="En">English, also the answer for a language the plugin does not speak.</param>
/// <param name="Ru">Russian.</param>
/// <param name="Hy">Armenian.</param>
internal sealed record Sentence(string En, string Ru, string Hy)
{
    /// <summary>The sentence in a language.</summary>
    /// <param name="language">The call's two-letter language.</param>
    /// <returns>The text; English for any language other than <c>ru</c> and <c>hy</c>.</returns>
    public string In(string? language)
    {
        return language switch
        {
            "ru" => Ru,
            "hy" => Hy,
            _ => En,
        };
    }
}
