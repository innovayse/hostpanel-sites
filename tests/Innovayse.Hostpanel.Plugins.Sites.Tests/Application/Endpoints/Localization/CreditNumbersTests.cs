using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Localization;

/// <summary>The grouped numbers of the balance tiles.</summary>
public sealed class CreditNumbersTests
{
    /// <summary>Whole credits are grouped the way the language does, and a part of a credit is not counted.</summary>
    /// <param name="language">The language.</param>
    /// <param name="expected">The text.</param>
    [Theory]
    [InlineData("en", "1,025,500")]
    [InlineData("ru", "1\u00a0025\u00a0500")]
    [InlineData("hy", "1\u00a0025\u00a0500")]
    public void Whole_GroupsTheDigits(string language, string expected)
    {
        Assert.Equal(expected, CreditNumbers.Whole(1025500.9m, language));
    }
}
