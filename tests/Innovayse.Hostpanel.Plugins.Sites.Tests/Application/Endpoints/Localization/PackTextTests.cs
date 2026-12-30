using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Localization;

/// <summary>The sentence of a pack on a client's card.</summary>
public sealed class PackTextTests
{
    /// <summary>The name is written once, the credits only when it does not state them, with the language's digit grouping.</summary>
    /// <param name="language">The call's language.</param>
    /// <param name="name">The pack's name.</param>
    /// <param name="expected">The sentence.</param>
    [Theory]
    [InlineData("en", "25 000 credits", "25 000 credits, 1,250.5 USD")]
    [InlineData("en", "25,000 credits", "25,000 credits, 1,250.5 USD")]
    [InlineData("en", "Starter", "Starter, 25,000 credits, 1,250.5 USD")]
    [InlineData("en", "Plan 250000", "Plan 250000, 25,000 credits, 1,250.5 USD")]
    [InlineData("ru", "Старт", "Старт, кредитов: 25\u00a0000, 1\u00a0250,5 USD")]
    [InlineData("hy", "25000 կրեդիտ", "25000 կրեդիտ, 1\u00a0250,5 USD")]
    public void Of_NamesThePackOnce(string language, string name, string expected)
    {
        Assert.Equal(expected, PackText.Of(language, name, 25000, 1250.5m, "USD"));
    }
}
