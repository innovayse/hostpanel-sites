using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Hosting;

/// <summary><see cref="HostingLayout"/>: the labels the plugin asks the host for are accepted by the host's own rule.</summary>
public sealed class HostingLayoutTests
{
    /// <summary>Every database label the plugin sends matches the host's database label rule, so a real create is not refused.</summary>
    /// <param name="label">The label under test.</param>
    [Theory]
    [InlineData(HostingLayout.LiveDatabaseLabel)]
    [InlineData(HostingLayout.PreviewDatabaseLabel)]
    public void Database_labels_match_the_host_rule(string label)
    {
        Regex.IsMatch(label, HostingLayout.DatabaseLabelPattern).Should().BeTrue();
    }

    /// <summary>The rule rejects the labels the plugin used to send, so the test above would have caught them.</summary>
    /// <param name="label">A label the host refuses.</param>
    [Theory]
    [InlineData("AI site live")]
    [InlineData("Live")]
    [InlineData("1live")]
    [InlineData("averyveryverylonglabel")]
    public void The_rule_rejects_labels_with_spaces_capitals_digits_first_or_too_long(string label)
    {
        Regex.IsMatch(label, HostingLayout.DatabaseLabelPattern).Should().BeFalse();
    }
}
