using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Microsoft.AspNetCore.DataProtection;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Security;

/// <summary><see cref="DataProtectionAiKeyProtector"/>: a key is encrypted for its owner alone.</summary>
public sealed class DataProtectionAiKeyProtectorTests
{
    /// <summary>The cipher text does not hold the key and reads back only for the owner it was made for.</summary>
    [Fact]
    public void A_protected_key_reads_back_only_for_its_owner()
    {
        var protector = new DataProtectionAiKeyProtector(new EphemeralDataProtectionProvider());
        AiApiKey.TryParse(Calls.ClientKey, out var key).Should().BeTrue();

        var cipher = protector.Protect(key!, "hp1:one");

        cipher.Should().NotContain(Calls.ClientKey);
        protector.Unprotect(cipher, "hp1:one")!.Value.Should().Be(Calls.ClientKey);
        protector.Unprotect(cipher, "hp1:two").Should().BeNull();
    }

    /// <summary>Text made under another key ring, or not by the protector at all, reads as nothing.</summary>
    [Fact]
    public void Text_of_another_key_ring_reads_as_nothing()
    {
        AiApiKey.TryParse(Calls.ClientKey, out var key).Should().BeTrue();
        var cipher = new DataProtectionAiKeyProtector(new EphemeralDataProtectionProvider()).Protect(key!, "hp1:one");
        var other = new DataProtectionAiKeyProtector(new EphemeralDataProtectionProvider());

        other.Unprotect(cipher, "hp1:one").Should().BeNull();
        other.Unprotect("not a cipher text", "hp1:one").Should().BeNull();
    }
}
