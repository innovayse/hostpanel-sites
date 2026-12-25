using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Domain;

/// <summary><see cref="AiAccountAddress"/>: where clients create keys and buy credits.</summary>
public sealed class AiAccountAddressTests
{
    /// <summary>The key page is under the address, with the owner reference escaped as the scope.</summary>
    [Fact]
    public void The_key_page_is_scoped_to_the_owner_reference()
    {
        AiAccountAddress.TryParse("https://account.example.test/app/", out var address).Should().BeTrue();

        address!.Url.Should().Be("https://account.example.test/app");
        address.ApiKeysUrl("hp1:abc").Should().Be("https://account.example.test/app/api-keys?scope=hp1%3Aabc");
    }

    /// <summary>Only a plain https address is taken.</summary>
    /// <param name="value">The setting's text.</param>
    [Theory]
    [InlineData("http://account.example.test")]
    [InlineData("https://user@account.example.test")]
    [InlineData("https://account.example.test?a=1")]
    [InlineData("https://account.example.test#a")]
    [InlineData("javascript:alert(1)")]
    [InlineData("account.example.test")]
    public void Only_a_plain_https_address_is_taken(string value)
    {
        AiAccountAddress.TryParse(value, out _).Should().BeFalse();
    }
}
