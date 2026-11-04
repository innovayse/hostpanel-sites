using System.Globalization;

namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>The body of <c>PUT .../targets/{environment}</c>.</summary>
/// <param name="Host">SSH host name or address.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">The hosting account's user name.</param>
/// <param name="Domain">The account's domain.</param>
/// <param name="PrivateKey">The deploy key, OpenSSH, unencrypted; sent once and kept nowhere by the plugin.</param>
internal sealed record TargetBody(string Host, int Port, string User, string Domain, string PrivateKey)
{
    /// <summary>Describes the target without its key, so a log line or exception can never carry it.</summary>
    /// <returns>The address, e.g. <c>user@host:22 (example.test)</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{User}@{Host}:{Port} ({Domain})");
}
