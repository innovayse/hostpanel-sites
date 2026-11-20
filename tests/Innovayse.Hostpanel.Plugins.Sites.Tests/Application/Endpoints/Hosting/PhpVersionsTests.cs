using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Hosting;

/// <summary><see cref="PhpVersions"/>: the highest PHP the account offers that is 8.3 or newer, in the host's own naming.</summary>
public sealed class PhpVersionsTests
{
    /// <summary>The highest suitable version is chosen, compared as numbers (8.10 is above 8.9) and answered as the host names it.</summary>
    /// <param name="offered">The versions the host offers, comma-separated.</param>
    /// <param name="expected">The one chosen, or null when none is suitable.</param>
    [Theory]
    [InlineData("8.2,8.3,8.4", "8.4")]
    [InlineData("8.4,8.2,7.4,8.3", "8.4")]
    [InlineData("php8.3,php8.4,php8.2", "php8.4")]
    [InlineData("php83,php84,php82", "php84")]
    [InlineData("8.9,8.10", "8.10")]
    [InlineData("8.3.12,8.3.4", "8.3.12")]
    [InlineData("8.3", "8.3")]
    [InlineData("8.2,7.4,5.6", null)]
    [InlineData("", null)]
    [InlineData("latest,default", null)]
    public void The_highest_version_of_8_3_or_newer_is_chosen(string offered, string? expected)
    {
        var versions = offered.Split(',', StringSplitOptions.RemoveEmptyEntries);

        PhpVersions.Highest(versions).Should().Be(expected);
    }
}
