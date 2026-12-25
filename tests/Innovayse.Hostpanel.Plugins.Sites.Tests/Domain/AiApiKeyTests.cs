using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Domain;

/// <summary><see cref="AiApiKey"/>: the shape of a client's key, and what of it may be shown.</summary>
public sealed class AiApiKeyTests
{
    /// <summary>A key of the right shape is read, pasted with spaces or not, and only its prefix is ever printed.</summary>
    [Fact]
    public void A_well_formed_key_is_read_and_prints_only_its_prefix()
    {
        AiApiKey.TryParse($"  {Calls.ClientKey}\n", out var key).Should().BeTrue();

        key!.Value.Should().Be(Calls.ClientKey);
        key!.DisplayPrefix.Should().Be(Calls.ClientKey[..12]);
        key!.ToString().Should().NotContain(Calls.ClientKey);
    }

    /// <summary>Anything else is not a key.</summary>
    /// <param name="value">The pasted text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("aik_short")]
    [InlineData("sk_CLIENTSECRET0123456789abcdefghijklmnopqrs-_")]
    [InlineData("aik_CLIENTSECRET0123456789abcdefghijklmnopqrs-_x")]
    [InlineData("aik_CLIENTSECRET0123456789abcdefghijklmnopqrs-=")]
    [InlineData("aik_CLIENTSECRET0123456789 bcdefghijklmnopqrs-_")]
    public void Anything_else_is_not_a_key(string? value)
    {
        AiApiKey.TryParse(value, out _).Should().BeFalse();
    }
}
