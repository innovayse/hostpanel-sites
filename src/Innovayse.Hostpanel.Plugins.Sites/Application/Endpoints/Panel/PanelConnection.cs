using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>The owner's connected AI account.</summary>
/// <param name="Key">The panel's key, decrypted for this call only.</param>
/// <param name="OwnerPrefix">The prefix the server chose for this panel's owner references.</param>
/// <param name="OrganizationName">The organization that approved.</param>
internal sealed record PanelConnection(AiApiKey Key, string OwnerPrefix, string OrganizationName);
