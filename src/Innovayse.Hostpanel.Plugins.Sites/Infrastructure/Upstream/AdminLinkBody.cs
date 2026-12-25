namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST sites/{id}/admin-link</c>.</summary>
/// <param name="Email">The address the owner is signed in with on the site.</param>
internal sealed record AdminLinkBody(string Email);
