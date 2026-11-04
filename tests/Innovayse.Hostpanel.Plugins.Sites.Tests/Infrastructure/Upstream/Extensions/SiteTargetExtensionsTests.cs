using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream.Extensions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream.Extensions;

/// <summary><see cref="SiteTargetExtensions"/>: the one wire form of a <see cref="SiteTarget"/>.</summary>
public sealed class SiteTargetExtensionsTests
{
    /// <summary>Each defined target maps to its lower-case segment, and the values start at 1.</summary>
    /// <param name="name">The target's name (the enum is internal, so a public test takes its name).</param>
    /// <param name="segment">The expected segment.</param>
    /// <param name="value">The expected numeric value.</param>
    [Theory]
    [InlineData(nameof(SiteTarget.Stage), "stage", 1)]
    [InlineData(nameof(SiteTarget.Prod), "prod", 2)]
    public void Each_defined_target_maps_to_its_segment(string name, string segment, int value)
    {
        var target = Enum.Parse<SiteTarget>(name);
        target.ToPathSegment().Should().Be(segment);
        ((int)target).Should().Be(value);
    }

    /// <summary>An undefined value is refused rather than sent as a number.</summary>
    [Fact]
    public void An_undefined_value_is_refused()
    {
        var act = () => ((SiteTarget)0).ToPathSegment();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
