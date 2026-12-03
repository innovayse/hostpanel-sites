using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Domain;

/// <summary><see cref="FrameOrigin"/>: the client portal address reduced to the one origin the site service accepts.</summary>
public sealed class FrameOriginTests
{
    /// <summary>An https address becomes its scheme, lowercase host and non-default port; path, query and fragment are dropped.</summary>
    /// <param name="address">The client portal address.</param>
    /// <param name="expected">The origin.</param>
    [Theory]
    [InlineData("https://portal.example.test", "https://portal.example.test")]
    [InlineData("https://Portal.EXAMPLE.test/client/sites?x=1#top", "https://portal.example.test")]
    [InlineData("https://portal.example.test:8443/client", "https://portal.example.test:8443")]
    [InlineData("https://portal.example.test:443/", "https://portal.example.test")]
    [InlineData("https://10.0.0.5:3000", "https://10.0.0.5:3000")]
    public void An_https_address_gives_its_origin(string address, string expected) =>
        FrameOrigin.Of(new Uri(address)).Should().Be(expected);

    /// <summary>No address, a scheme other than https, and user info give no origin.</summary>
    /// <param name="address">The client portal address, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("http://portal.example.test")]
    [InlineData("http://portal.example.test:443")]
    [InlineData("ftp://portal.example.test")]
    [InlineData("https://user:pass@portal.example.test")]
    [InlineData("https://[::1]:8443")]
    public void Anything_else_gives_no_origin(string? address) =>
        FrameOrigin.Of(address is null ? null : new Uri(address)).Should().BeNull();
}
