namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A hosting account a site deploys to, as innovayse-sites shows it (never its key).</summary>
/// <param name="Host">SSH host name or address.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">The hosting account's user name.</param>
/// <param name="Domain">The account's domain, which the site is served on.</param>
/// <param name="HasKey">Whether innovayse-sites holds a deploy key for the account.</param>
internal sealed record TargetInfo(string Host, int Port, string User, string Domain, bool HasKey);
