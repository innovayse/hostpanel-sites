using System.Reflection;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Localization;

/// <summary>
/// <see cref="Texts"/>, the sentences the routes answer with: every one is written in the three languages the host speaks,
/// takes the same values in each, and has a key constant in <see cref="TextKeys"/> that the code names it by.
/// </summary>
public sealed partial class TextsTests
{
    /// <summary>The three languages the package ships.</summary>
    private static readonly string[] Languages = ["en", "ru", "hy"];

    /// <summary>Every key of <see cref="Texts"/>, as test data.</summary>
    /// <returns>One key per row.</returns>
    public static TheoryData<string> AllKeys()
    {
        var data = new TheoryData<string>();
        foreach (var key in Texts.Keys)
        {
            data.Add(key);
        }

        return data;
    }

    /// <summary>Matches a <c>{n}</c> or <c>{n:format}</c> placeholder of a sentence and captures its index.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\{(\d+)(?::[^}]*)?\}")]
    private static partial Regex Placeholder();

    /// <summary>The placeholder indexes a sentence uses.</summary>
    /// <param name="sentence">The sentence.</param>
    /// <returns>The distinct indexes, ascending.</returns>
    private static int[] PlaceholdersOf(string sentence) =>
        Placeholder().Matches(sentence).Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Distinct().Order().ToArray();

    /// <summary>A sentence is written in all three languages and each takes the same values as the English one.</summary>
    /// <param name="key">The sentence's key.</param>
    [Theory]
    [MemberData(nameof(AllKeys))]
    public void Every_sentence_is_written_in_all_three_languages_with_the_same_placeholders(string key)
    {
        var english = Texts.Get(key, "en");
        foreach (var language in Languages)
        {
            Texts.Get(key, language).Should().NotBeNullOrWhiteSpace($"{key} in {language}");
            PlaceholdersOf(Texts.Get(key, language)).Should().Equal(PlaceholdersOf(english), $"{key} in {language}");
        }
    }

    /// <summary>A sentence for a language the plugin does not speak is the English one.</summary>
    [Fact]
    public void A_language_the_plugin_does_not_speak_gets_the_english_sentence()
    {
        Texts.Get(TextKeys.StatusConnected, "de").Should().Be(Texts.Get(TextKeys.StatusConnected, "en"));
        Texts.Get(TextKeys.StatusConnected, null).Should().Be(Texts.Get(TextKeys.StatusConnected, "en"));
    }

    /// <summary>Every key constant names a sentence, so a renamed sentence cannot leave a constant that throws at run time.</summary>
    [Fact]
    public void Every_key_constant_names_a_sentence()
    {
        var constants = typeof(TextKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        constants.Should().NotBeEmpty();
        Texts.Keys.Should().Contain(constants);
        constants.Should().OnlyHaveUniqueItems();
    }

    /// <summary>The service names in the status lines are generic: no sentence names an internal service.</summary>
    [Fact]
    public void No_sentence_names_an_internal_service()
    {
        foreach (var key in Texts.Keys)
        {
            foreach (var language in Languages)
            {
                Texts.Get(key, language, "x", "y", "z", "w").Should().NotContainEquivalentOf("innovayse", $"{key} in {language}");
            }
        }
    }
}
