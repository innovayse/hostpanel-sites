using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Domain;

/// <summary>
/// <see cref="OwnerRef"/>: the owner-reference rule shared by the site service and the AI service (same vectors as their
/// <c>SiteOwnerRefTests</c>), and the client-level owner a hostpanel client becomes there.
/// </summary>
public sealed class OwnerRefTests
{
    /// <summary>Normalize trims and lowercases ascii.</summary>
    /// <param name="input">The owner reference as given.</param>
    /// <param name="expected">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("  HP-Abc:12_x ", "hp-abc:12_x")]
    [InlineData("svc-1", "svc-1")]
    [InlineData("", "")]
    public void Normalize_trims_and_lowercases_ascii(string input, string expected)
    {
        OwnerRef.Normalize(input).Should().Be(expected);
    }

    /// <summary>Normalize null is empty and non ascii is not folded.</summary>
    [Fact]
    public void Normalize_null_is_empty_and_non_ascii_is_not_folded()
    {
        OwnerRef.Normalize(null).Should().BeEmpty();
        // The Kelvin sign is not folded onto ASCII k: it stays and is therefore invalid.
        OwnerRef.Normalize("\u212A").Should().Be("\u212A");
        OwnerRef.IsValid("\u212A").Should().BeFalse();
    }

    /// <summary>IsValid follows the character set.</summary>
    /// <param name="value">The value under test.</param>
    /// <param name="valid">Whether the value is expected to be valid.</param>
    [Theory]
    [InlineData("Svc-1", true)]
    [InlineData("a:b_c-d", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("a/b", false)]
    [InlineData("a.b", false)]
    [InlineData("a b", false)]
    [InlineData("a%20", false)]
    public void IsValid_follows_the_character_set(string value, bool valid)
    {
        OwnerRef.IsValid(value).Should().Be(valid);
    }

    /// <summary>IsValid length limit is 64.</summary>
    [Fact]
    public void IsValid_length_limit_is_64()
    {
        OwnerRef.IsValid(new string('a', 64)).Should().BeTrue();
        OwnerRef.IsValid(new string('a', 65)).Should().BeFalse();
        OwnerRef.IsValid(null).Should().BeFalse();
    }

    /// <summary>FromClientRef is the prefix and 40 lower hex of the SHA-256 of the reference.</summary>
    [Fact]
    public void FromClientRef_is_the_prefix_and_40_lower_hex_of_the_sha256_of_the_reference()
    {
        const string clientRef = "Ab-9_xYzQ";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientRef))).ToLowerInvariant()[..40];

        var owner = OwnerRef.FromClientRef("hp1", clientRef);

        owner.Should().Be($"hp1:{hash}");
        OwnerRef.FromClientRef("hp1", clientRef).Should().Be(owner);
        OwnerRef.Normalize(owner).Should().Be(owner);
        OwnerRef.IsValid(owner).Should().BeTrue();
    }

    /// <summary>FromClientRef with the longest prefix fits 64 characters.</summary>
    [Fact]
    public void FromClientRef_with_the_longest_prefix_fits_64_characters()
    {
        var owner = OwnerRef.FromClientRef(new string('p', OwnerRef.MaxPrefixLength), "client");

        owner.Length.Should().BeLessThanOrEqualTo(64);
        OwnerRef.IsValid(owner).Should().BeTrue();
    }

    /// <summary>FromClientRef differs for different clients and for references that differ only in case.</summary>
    [Fact]
    public void FromClientRef_differs_for_different_clients_and_for_references_that_differ_only_in_case()
    {
        OwnerRef.FromClientRef("hp1", "abc").Should().NotBe(OwnerRef.FromClientRef("hp1", "abd"));
        OwnerRef.FromClientRef("hp1", "abc").Should().NotBe(OwnerRef.FromClientRef("hp1", "ABC"));
    }

    /// <summary>FromClientRef refuses a missing reference.</summary>
    /// <param name="clientRef">The client reference under test; null or blank.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void FromClientRef_refuses_a_missing_reference(string? clientRef)
    {
        var act = () => OwnerRef.FromClientRef("hp1", clientRef!);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>The prefixes the AI service gives a panel are taken, its random <c>p-</c> one among them.</summary>
    /// <param name="prefix">The owner prefix under test.</param>
    [Theory]
    [InlineData("p-s7519oonwjkr")]
    [InlineData("panel_7")]
    public void FromClientRef_takes_the_prefixes_the_ai_service_gives(string prefix) =>
        OwnerRef.FromClientRef(prefix, "client").Should().StartWith($"{prefix}:");

    /// <summary>FromClientRef refuses a prefix that is not 1 to 23 lowercase letters, digits, underscores or dashes.</summary>
    /// <param name="prefix">The owner prefix under test.</param>
    [Theory]
    [InlineData("")]
    [InlineData("HP1")]
    [InlineData("hp:1")]
    [InlineData("abcdefghijklmnopqrstuvwx")]
    public void FromClientRef_refuses_a_prefix_outside_the_rule(string prefix)
    {
        var act = () => OwnerRef.FromClientRef(prefix, "client");

        act.Should().Throw<ArgumentException>();
    }
}
