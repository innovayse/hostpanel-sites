namespace Innovayse.Hostpanel.Plugins.Sites.Fulfilment;

/// <summary>The two references a credit purchase is filed under at innovayse-ai.</summary>
/// <param name="Owner">The owner reference of the invoice's client, <c>{prefix}:{hash}</c>.</param>
/// <param name="Purchase">The purchase reference of the invoice, <c>{prefix}-inv-{invoiceId}</c>.</param>
internal sealed record CreditKeys(string Owner, string Purchase);
