namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST internal/sites/credits/revoke</c>.</summary>
/// <param name="OwnerRef">The owner reference, already normalised.</param>
/// <param name="ExternalRef">The invoice reference of the purchase.</param>
/// <param name="RefundedCredits">The credits that should have been taken back in total, not this time only.</param>
internal sealed record RevokeBody(string OwnerRef, string ExternalRef, decimal RefundedCredits);
