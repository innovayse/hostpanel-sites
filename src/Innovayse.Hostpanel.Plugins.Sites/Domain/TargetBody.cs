namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The body of <c>PUT .../targets/{environment}</c>.</summary>
/// <param name="Host">SSH host.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">Account user.</param>
/// <param name="Domain">The account's domain.</param>
/// <param name="PrivateKey">The deploy key, OpenSSH, unencrypted; sent once and kept nowhere by the plugin.</param>
internal sealed record TargetBody(string Host, int Port, string User, string Domain, string PrivateKey)
{
    /// <summary>Describes the target without its key.</summary>
    /// <returns>The address.</returns>
    public override string ToString() => $"{User}@{Host}:{Port} ({Domain})";
}
