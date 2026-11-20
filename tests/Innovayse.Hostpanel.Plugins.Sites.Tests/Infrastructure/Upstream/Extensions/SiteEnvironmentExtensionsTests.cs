using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream.Extensions;

/// <summary><see cref="SiteEnvironmentExtensions"/>: the one wire form of a <see cref="SiteEnvironment"/>.</summary>
public sealed class SiteEnvironmentExtensionsTests
{
    /// <summary>Each defined environment maps to its lower-case segment, and the values start at 1.</summary>
    /// <param name="name">The environment's name (the enum is internal, so a public test takes its name).</param>
    /// <param name="segment">The expected segment.</param>
    /// <param name="value">The expected numeric value.</param>
    [Theory]
    [InlineData(nameof(SiteEnvironment.Preview), "stage", 1)]
    [InlineData(nameof(SiteEnvironment.Prod), "prod", 2)]
    public void Each_defined_environment_maps_to_its_segment(string name, string segment, int value)
    {
        var environment = Enum.Parse<SiteEnvironment>(name);
        environment.ToPathSegment().Should().Be(segment);
        ((int)environment).Should().Be(value);
    }

    /// <summary>An undefined value is refused rather than sent as a number.</summary>
    [Fact]
    public void An_undefined_value_is_refused()
    {
        var act = () => ((SiteEnvironment)0).ToPathSegment();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
