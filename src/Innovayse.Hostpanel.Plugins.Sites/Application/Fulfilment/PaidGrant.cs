using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;

/// <summary>The grant one pack product of an invoice was delivered as.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="Reference">The grant's reference at the AI service.</param>
/// <param name="Grant">Where the grant stands.</param>
/// <param name="CreditPrice">What one of its credits was sold for, before tax; zero for a free pack.</param>
internal sealed record PaidGrant(int ProductId, string Reference, PanelGrant Grant, decimal CreditPrice)
{
    /// <summary>The credits that refunds can take back in all: those taken already and those not used.</summary>
    public decimal Returnable => Grant.Refunded + Grant.Unspent;
}
