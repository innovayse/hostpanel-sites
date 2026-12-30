using System.Net;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;

/// <summary>
/// Delivers paid credit packs: a paid invoice grants the credits of its pack lines to the client's balance, a refund
/// takes unspent credits back. Each grant's reference is derived from the invoice, the product and the client, so a
/// delivery repeated changes nothing; anything that cannot be done now throws, for the host to try again.
/// </summary>
internal sealed class CreditFulfilment
{
    /// <summary>The panel routes of the AI service.</summary>
    private readonly IPanelApi _panel;

    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>The names the clients are known by.</summary>
    private readonly ClientDirectory _directory;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CreditFulfilment"/> class.</summary>
    /// <param name="panel">The panel routes of the AI service.</param>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="directory">The names the clients are known by.</param>
    /// <param name="logger">Logger.</param>
    public CreditFulfilment(IPanelApi panel, PanelStore store, ClientDirectory directory, ILogger logger)
    {
        _panel = panel;
        _store = store;
        _directory = directory;
        _logger = logger;
    }

    /// <summary>Whether a line sells one of this plugin's packs; the host stores SKUs in upper case.</summary>
    /// <param name="line">The line.</param>
    /// <returns>True for a pack line.</returns>
    public static bool IsPack(FulfilmentLine line) =>
        line.Sku?.StartsWith($"{PluginSettings.PluginId}:", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Grants the credits of the invoice's packs.</summary>
    /// <param name="context">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="InvalidOperationException">The panel is not connected, or a pack line names no credits.</exception>
    /// <exception cref="UpstreamException">The AI service failed; the host tries again.</exception>
    public async Task PaidAsync(InvoicePaidContext context, CancellationToken ct)
    {
        var packs = Packs(context.Lines);
        if (packs.Count == 0)
        {
            return;
        }

        var connection = await ConnectionAsync(ct);
        var owner = OwnerRef.FromClientRef(connection.OwnerPrefix, context.ClientRef);
        foreach (var (productId, lines) in packs)
        {
            try
            {
                await _panel.GrantAsync(
                    connection.Key, owner, Reference(context.InvoiceId, productId, owner), CreditsOf(lines), GrantKinds.Purchase, ct);
                _logger.LogInformation("Granted the credits of invoice {InvoiceId}, product {ProductId}.", context.InvoiceId, productId);
            }
            catch (UpstreamException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
            {
                // An earlier delivery granted this reference before the owner changed the pack: what was granted stands, and
                // throwing would have the host deliver the invoice again without end.
                _logger.LogWarning(
                    "The credits of invoice {InvoiceId}, product {ProductId} were already granted with another amount.", context.InvoiceId, productId);
            }
        }

        await _directory.RememberNumberAsync(owner, context.ClientId, ct);
    }

    /// <summary>
    /// Caps a refund at what the client gave for the invoice, account credit included, less the money of the credits used and the
    /// money already refunded. Credits a running
    /// turn holds count as used, because they cannot be taken back. A refund is not capped while no pack credit is used.
    /// </summary>
    /// <param name="context">The invoice and the amount asked.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The advice.</returns>
    /// <exception cref="InvalidOperationException">The panel is not connected, so what was used cannot be known.</exception>
    /// <exception cref="UpstreamException">The AI service failed, so what was used cannot be known.</exception>
    public async Task<RefundAdvice> AdviseAsync(RefundAdviceContext context, CancellationToken ct)
    {
        var packs = Packs(context.Lines);
        if (packs.Count == 0)
        {
            return new RefundAdvice(context.RequestedAmount, null);
        }

        var connection = await ConnectionAsync(ct);
        var owner = OwnerRef.FromClientRef(connection.OwnerPrefix, context.ClientRef);
        var usedMoney = 0m;
        // What no running turn holds, which is the most the AI service takes back, shared by the grants of this invoice.
        var free = (await _panel.ClientAsync(connection.Key, owner, ct)).Remaining;
        foreach (var (productId, lines) in packs)
        {
            var grant = await _panel.FindGrantAsync(connection.Key, owner, Reference(context.InvoiceId, productId, owner), ct);
            if (grant is null || grant.Credits <= 0m)
            {
                continue;
            }

            // The pack's own gross price, from its net line and the invoice's tax rate. Scaling by the invoice total would
            // be wrong: that also holds lines a plugin is not shown, such as domains, and leaves out the account credit.
            var gross = lines.Sum(line => line.Amount) * (1m + (context.TaxRate / 100m));
            var takeable = Math.Min(grant.Unspent, free);
            free -= takeable;
            var used = Math.Max(0m, grant.Credits - takeable - grant.Refunded);
            usedMoney += gross * used / grant.Credits;
        }

        if (usedMoney <= 0m)
        {
            return new RefundAdvice(context.RequestedAmount, null);
        }

        // The request is this refund alone, so what earlier refunds returned comes off the cap too.
        var cap = Math.Max(0m, Math.Floor((context.InvoiceTotal + context.AccountCredit - usedMoney - context.AmountRefunded) * 100m) / 100m);
        return cap < context.RequestedAmount
            ? new RefundAdvice(cap, Texts.Get(TextKeys.RefundUsedCredits, context.Language))
            : new RefundAdvice(context.RequestedAmount, null);
    }

    /// <summary>
    /// Takes back the share of each pack's credits that the money refunded so far is of what the client gave for the invoice, so
    /// credits paid with account credit stay when only the rest is refunded. The host does not
    /// say which line was refunded, so on a mixed invoice the share is proportional. The AI service takes only unspent
    /// credits no running turn holds; while some of the target is still held the delivery throws, and the target is
    /// cumulative, so the repeat takes the rest and a repeated delivery changes nothing.
    /// </summary>
    /// <param name="context">The invoice and everything refunded so far.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="InvalidOperationException">The panel is not connected, or a running turn holds credits to take back.</exception>
    /// <exception cref="UpstreamException">The AI service failed; the host tries again.</exception>
    public async Task RefundedAsync(InvoiceRefundedContext context, CancellationToken ct)
    {
        var packs = Packs(context.Lines);
        if (packs.Count == 0 || context.InvoiceTotal <= 0m)
        {
            return;
        }

        var connection = await ConnectionAsync(ct);
        var owner = OwnerRef.FromClientRef(connection.OwnerPrefix, context.ClientRef);
        var share = Math.Clamp(context.RefundedAmount / (context.InvoiceTotal + context.AccountCredit), 0m, 1m);
        var grants = new List<PaidGrant>();
        foreach (var (productId, lines) in packs)
        {
            var reference = Reference(context.InvoiceId, productId, owner);
            if (await _panel.FindGrantAsync(connection.Key, owner, reference, ct) is { Credits: > 0m } grant)
            {
                grants.Add(new PaidGrant(productId, reference, grant, lines.Sum(line => line.Amount) / grant.Credits));
            }
        }

        var held = false;
        foreach (var (paid, target) in Targets(grants, share))
        {
            var refund = await _panel.RefundGrantAsync(connection.Key, owner, paid.Reference, target, ct);
            held |= refund.Refunded < target && paid.Grant.Unspent > refund.Refunded - paid.Grant.Refunded;
            _logger.LogInformation("Took back credits of invoice {InvoiceId}, product {ProductId}.", context.InvoiceId, paid.ProductId);
        }

        // After every pack had its turn, so that one held pack does not keep back the others.
        if (held)
        {
            throw new InvalidOperationException("A running turn holds some of the refunded credits; they are taken back later.");
        }
    }

    /// <summary>
    /// How many credits to have taken back of each grant for the share refunded. A pack with too few unused credits left
    /// cannot give its share, so the money it is short of is taken from the unused credits of the other packs, at their price.
    /// </summary>
    /// <param name="grants">The invoice's grants.</param>
    /// <param name="share">The part of what the client gave that was refunded so far, 0 to 1.</param>
    /// <returns>The cumulative target of each grant that has one.</returns>
    private static IReadOnlyList<(PaidGrant Paid, int Target)> Targets(IReadOnlyList<PaidGrant> grants, decimal share)
    {
        var own = grants
            .Select(paid => (Paid: paid, Target: Math.Round(paid.Grant.Credits * share, MidpointRounding.AwayFromZero)))
            .ToList();
        var missing = own.Sum(row => Math.Max(0m, row.Target - row.Paid.Returnable) * row.Paid.CreditPrice);
        var targets = new List<(PaidGrant Paid, int Target)>();
        foreach (var (paid, target) in own)
        {
            var extra = missing > 0m && paid.CreditPrice > 0m
                ? Math.Round(Math.Clamp(missing / paid.CreditPrice, 0m, Math.Max(0m, paid.Returnable - target)), MidpointRounding.AwayFromZero)
                : 0m;
            missing -= extra * paid.CreditPrice;
            if (target + extra > 0m)
            {
                targets.Add((paid, (int)(target + extra)));
            }
        }

        return targets;
    }

    /// <summary>The pack lines of an invoice, by product.</summary>
    /// <param name="lines">Every product line.</param>
    /// <returns>The lines of each pack product, lowest product id first.</returns>
    private static IReadOnlyList<(int ProductId, IReadOnlyList<FulfilmentLine> Lines)> Packs(IReadOnlyList<FulfilmentLine> lines) =>
        lines.Where(IsPack)
            .GroupBy(line => line.ProductId)
            .OrderBy(group => group.Key)
            .Select(group => (group.Key, (IReadOnlyList<FulfilmentLine>)group.ToList()))
            .ToList();

    /// <summary>The credits of one product's lines.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>Each line's credits times its quantity, together.</returns>
    /// <exception cref="InvalidOperationException">A line names no credits.</exception>
    /// <exception cref="OverflowException">The credits together pass the largest grant.</exception>
    private static int CreditsOf(IReadOnlyList<FulfilmentLine> lines)
    {
        var total = 0;
        foreach (var line in lines)
        {
            var credits = CreditPack.Credits(line.Metadata)
                ?? throw new InvalidOperationException($"The pack of product {line.ProductId} names no credits.");
            total = checked(total + (credits * line.Quantity));
        }

        return total;
    }

    /// <summary>
    /// The reference of one grant. The client's hash keeps two installations that share an AI account, whose invoice numbers
    /// repeat, from colliding.
    /// </summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="productId">The product.</param>
    /// <param name="ownerRef">The client's owner.</param>
    /// <returns>The reference.</returns>
    private static string Reference(int invoiceId, int productId, string ownerRef) =>
        FormattableString.Invariant($"invoice-{invoiceId}-{productId}-{OwnerRef.Hash(ownerRef)[..12]}");

    /// <summary>The owner's connection, which every delivery needs.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection.</returns>
    /// <exception cref="InvalidOperationException">The panel is not connected.</exception>
    private async Task<PanelConnection> ConnectionAsync(CancellationToken ct) =>
        await _store.ConnectionAsync(ct)
            ?? throw new InvalidOperationException("The AI account is not connected, so credits cannot be delivered yet.");
}
