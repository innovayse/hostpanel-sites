namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of <c>POST internal/sites/owners/pause</c> and <c>.../resume</c>.</summary>
/// <param name="OwnerRef">The owner reference, already normalised.</param>
/// <param name="ExternalRef">The invoice that lapsed or was paid.</param>
internal sealed record OwnerInvoiceBody(string OwnerRef, string ExternalRef);
