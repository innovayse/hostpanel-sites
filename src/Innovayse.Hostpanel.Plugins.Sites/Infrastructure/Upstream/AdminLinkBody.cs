using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST sites/{id}/admin-link</c>.</summary>
/// <param name="Email">The address the owner is signed in with on the site.</param>
/// <param name="FrameOrigin">The one origin that may frame the admin, or null, which is left out, for a link opened in a tab.</param>
/// <param name="Environment"><c>stage</c> for the admin of the private preview, or null, which is left out, for the live site.</param>
internal sealed record AdminLinkBody(
    string Email,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FrameOrigin = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Environment = null);
