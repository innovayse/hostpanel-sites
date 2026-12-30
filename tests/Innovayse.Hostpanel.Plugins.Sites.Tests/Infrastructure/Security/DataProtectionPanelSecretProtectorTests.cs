using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Security;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Microsoft.AspNetCore.DataProtection;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Security;

/// <summary><see cref="DataProtectionPanelSecretProtector"/>: the panel's secrets are encrypted at rest.</summary>
public sealed class DataProtectionPanelSecretProtectorTests
{
    /// <summary>The cipher text does not hold the secret and reads back.</summary>
    [Fact]
    public void A_protected_secret_reads_back()
    {
        var protector = new DataProtectionPanelSecretProtector(new EphemeralDataProtectionProvider());

        var cipher = protector.Protect(Calls.PanelKey);

        cipher.Should().NotContain(Calls.PanelKey);
        protector.Unprotect(cipher).Should().Be(Calls.PanelKey);
    }

    /// <summary>Text made under another key ring, or not by the protector at all, reads as nothing.</summary>
    [Fact]
    public void Text_of_another_key_ring_reads_as_nothing()
    {
        var cipher = new DataProtectionPanelSecretProtector(new EphemeralDataProtectionProvider()).Protect(Calls.PanelKey);
        var other = new DataProtectionPanelSecretProtector(new EphemeralDataProtectionProvider());

        other.Unprotect(cipher).Should().BeNull();
        other.Unprotect("not a cipher text").Should().BeNull();
    }
}
