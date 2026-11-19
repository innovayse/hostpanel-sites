using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The body of <c>PUT .../targets/prod</c>: the one hosting account both environments of a site live in.</summary>
/// <param name="Host">SSH host name or address.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">The hosting account's user name.</param>
/// <param name="Domain">The account's domain, which the live site is served on.</param>
/// <param name="PrivateKey">The deploy key, OpenSSH, unencrypted; sent once and kept nowhere by the plugin.</param>
/// <param name="PreviewDomain">The host name the private preview is served on, in the same account.</param>
internal sealed record TargetBody(string Host, int Port, string User, string Domain, string PrivateKey, string PreviewDomain)
{
    /// <summary>Describes the target without its key, so a log line or exception can never carry it.</summary>
    /// <returns>The address, e.g. <c>user@host:22 (example.test)</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{User}@{Host}:{Port} ({Domain})");
}
