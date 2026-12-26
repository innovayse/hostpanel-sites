namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>An owner on the launch allow-list: the body of <c>POST api/v1/access/allowed-owners</c>, and what the plugin reads of each entry of its list.</summary>
/// <param name="OwnerRef">The owner reference, in its canonical form.</param>
internal sealed record AllowedOwnerBody(string OwnerRef);
