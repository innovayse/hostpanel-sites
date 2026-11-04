namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A hosting account a site deploys to, as innovayse-sites shows it (never its key).</summary>
/// <param name="Host">SSH host.</param>
/// <param name="Port">SSH port.</param>
/// <param name="User">Account user.</param>
/// <param name="Domain">The account's domain.</param>
/// <param name="HasKey">Whether a key is set.</param>
internal sealed record TargetInfo(string Host, int Port, string User, string Domain, bool HasKey);
