using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.AiAccount;

/// <summary>A client's AI account with what the AI service says about its key.</summary>
/// <param name="State">The state of the account.</param>
/// <param name="Connection">The stored key, or null when there is none.</param>
internal sealed record AiAccountStatus(AiAccountState State, AiConnection? Connection);
