using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Domain;

/// <summary>
/// <see cref="SiteStateJsonConverter"/>: a state is read by exact member name, or by the two numbers written before the
/// states were numbered from 1, and nothing else reads.
/// </summary>
public sealed class SiteStateJsonConverterTests
{
    /// <summary>The options a record is read with.</summary>
    private static readonly JsonSerializerOptions Options = new() { Converters = { new SiteStateJsonConverter() } };

    /// <summary>A member name reads as that member and writes back as its name.</summary>
    /// <param name="json">The stored JSON.</param>
    /// <param name="expected">The name of the state it reads as.</param>
    [Theory]
    [InlineData("\"Creating\"", "Creating")]
    [InlineData("\"Ready\"", "Ready")]
    [InlineData("\"Targeted\"", "Targeted")]
    [InlineData("\"WebsitesReady\"", "WebsitesReady")]
    [InlineData("\"LivePrepared\"", "LivePrepared")]
    [InlineData("0", "Creating")]
    [InlineData("1", "Ready")]
    public void Reads_a_member_name_and_the_legacy_numbers(string json, string expected)
    {
        var state = JsonSerializer.Deserialize<SiteState>(json, Options);

        state.ToString().Should().Be(expected);
        JsonSerializer.Serialize(state, Options).Should().Be($"\"{expected}\"");
    }

    /// <summary>The retired name of a site whose stage account was bound reads as creating, and is never written again.</summary>
    [Fact]
    public void The_retired_stage_bound_name_reads_as_creating()
    {
        var state = JsonSerializer.Deserialize<SiteState>("\"StageBound\"", Options);

        state.Should().Be(SiteState.Creating);
        JsonSerializer.Serialize(state, Options).Should().Be("\"Creating\"");
    }

    /// <summary>The numbers of the states are fixed: 3 belonged to the retired state and is not reused.</summary>
    [Fact]
    public void The_state_numbers_keep_the_retired_value_free()
    {
        new[] { SiteState.Creating, SiteState.Ready, SiteState.Targeted, SiteState.WebsitesReady, SiteState.LivePrepared }
            .Select(state => (int)state).Should().Equal(1, 2, 4, 5, 6);
    }

    /// <summary>A comma list, a number in a string, surrounding spaces, another letter case and an unknown word do not read.</summary>
    /// <param name="json">The stored JSON.</param>
    [Theory]
    [InlineData("\"Creating,Ready\"")]
    [InlineData("\"Creating, Ready\"")]
    [InlineData("\"3\"")]
    [InlineData("\"1\"")]
    [InlineData("\" Ready\"")]
    [InlineData("\"Ready \"")]
    [InlineData("\"ready\"")]
    [InlineData("\"Gone\"")]
    [InlineData("\"\"")]
    [InlineData("2")]
    public void Refuses_anything_but_one_exact_member_name(string json)
    {
        var read = () => JsonSerializer.Deserialize<SiteState>(json, Options);

        read.Should().Throw<JsonException>();
    }
}
