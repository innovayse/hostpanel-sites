using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;

/// <summary>A client's connected AI account.</summary>
/// <param name="Key">The client's key, decrypted for this call only.</param>
/// <param name="ConnectedAt">When the key was connected.</param>
internal sealed record AiConnection(AiApiKey Key, DateTimeOffset ConnectedAt);
