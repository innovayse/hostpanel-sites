namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The hosting account a site deploys to, both environments in it, as the site service shows it (never its key).</summary>
/// <param name="Host">SSH host name or address.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">The hosting account's user name.</param>
/// <param name="Domain">The account's domain, which the site is served on.</param>
/// <param name="HasKey">Whether the site service holds a deploy key for the account.</param>
/// <param name="PreviewDomain">The host name the private preview is served on, or null while none is set.</param>
internal sealed record TargetInfo(string Host, int Port, string User, string Domain, bool HasKey, string? PreviewDomain = null);
