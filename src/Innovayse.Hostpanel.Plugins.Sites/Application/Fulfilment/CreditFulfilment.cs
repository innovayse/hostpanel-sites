using System.Globalization;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;

/// <summary>
/// What happens to AI credits when the host tells the plugin about an invoice. Credits belong to the client: the owner
/// is <see cref="OwnerRef.FromClientRef"/> of the context's <c>ClientRef</c>, the purchase is keyed
/// <c>{prefix}-inv-{invoiceId}</c>, and every call is idempotent on it, as the host's at-least-once delivery needs.
/// </summary>
/// <remarks>
/// <para>
/// Paid: grant <c>Σ credits × quantity</c> of the credits lines, then resume the owner (a payment made after a lapse
/// ends the pause; the AI service ignores an older one).
/// </para>
/// <para>
/// Refund advice: <c>cap = otherAmount + creditAmount × unspent / granted</c>, rounded down to the cent, where
/// <c>creditAmount</c> is what the credits lines cost and <c>otherAmount</c> what the other product lines cost; an
/// invoice never granted here is not capped.
/// </para>
/// <para>
/// Refunded: the refund is read against the credits lines' amount, as the owner decided:
/// <c>target = floor(granted × min(1, refundedAmount / creditAmount))</c>, sent as the cumulative credits to take back,
/// so a replay or a second partial refund sends a target, never a delta. <c>refundedAmount</c> is everything refunded
/// on the invoice so far.
/// </para>
/// <para>Lapsed: pause the owner until a newer payment resumes it.</para>
/// </remarks>
internal sealed class CreditFulfilment
{
    /// <summary>The package the start credits are recorded as in the AI service's ledger.</summary>
    public const string StartCreditsPackage = "isites.start-credits";

    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>The AI service.</summary>
    private readonly IAiSitesApi _ai;

    /// <summary>Logger; handed invoice ids only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CreditFulfilment"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">The AI service.</param>
    /// <param name="logger">Logger.</param>
    public CreditFulfilment(PluginSettings settings, IAiSitesApi ai, ILogger logger)
    {
        _settings = settings;
        _ai = ai;
        _logger = logger;
    }

    /// <summary>Grants a paid invoice's credits and resumes the owner.</summary>
    /// <param name="context">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task PaidAsync(InvoicePaidContext context, CancellationToken ct)
    {
        var lines = CreditLines.From(context.InvoiceId, context.Lines, _settings);
        if (!lines.IsEmpty)
        {
            var (owner, purchase) = Keys(context.InvoiceId, context.ClientRef);
            await _ai.GrantAsync(owner, lines.Credits, purchase, lines.PackageCode, ct);
            await _ai.ResumeAsync(owner, purchase, ct);
            _logger.LogInformation("AI credits of invoice {InvoiceId} granted: {Credits}.", context.InvoiceId, lines.Credits);
        }

        await StartCreditsAsync(context, ct);
    }

    /// <summary>
    /// Grants the one-time start credits of every <c>startCredits</c> product on the invoice. The host tells the plugin
    /// neither the service nor whether an invoice is a renewal, so "first invoice only" is kept by the purchase key
    /// instead: <c>{owner}-start-p{productId}</c> is the same for every invoice of that client and product, and
    /// The AI service grants a purchase key once, so the first paid invoice grants and every renewal (a $0 invoice of a free
    /// product included) or replay is a no-op. A client therefore gets a product's start credits once, however many
    /// services of it they order.
    /// </summary>
    /// <param name="context">The paid invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task StartCreditsAsync(InvoicePaidContext context, CancellationToken ct)
    {
        var (owner, _) = Keys(context.InvoiceId, context.ClientRef);
        foreach (var productId in context.Lines.Select(line => line.ProductId).Distinct())
        {
            if (!_settings.StartCredits.TryGetValue(productId, out var credits))
            {
                continue;
            }

            var purchase = string.Create(CultureInfo.InvariantCulture, $"{owner}-start-p{productId}");
            await _ai.GrantAsync(owner, credits, purchase, StartCreditsPackage, ct);
            _logger.LogInformation(
                "AI start credits of product {ProductId} granted on invoice {InvoiceId}: {Credits} (once per client).",
                productId,
                context.InvoiceId,
                credits);
        }
    }

    /// <summary>Caps a refund by the credits still unused.</summary>
    /// <param name="context">The refund asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The advice.</returns>
    public async Task<RefundAdvice> AdviseAsync(RefundAdviceContext context, CancellationToken ct)
    {
        var allowed = new RefundAdvice(context.RequestedAmount, null);
        var lines = CreditLines.From(context.InvoiceId, context.Lines, _settings);
        if (lines.IsEmpty)
        {
            return allowed;
        }

        var (owner, purchase) = Keys(context.InvoiceId, context.ClientRef);
        if (await _ai.GetGrantAsync(owner, purchase, ct) is not { Granted: > 0 } grant)
        {
            return allowed;
        }

        var unused = lines.CreditAmount * grant.Unspent / grant.Granted;
        var cap = Math.Floor((lines.OtherAmount + unused) * 100m) / 100m;
        if (cap >= context.RequestedAmount)
        {
            return allowed;
        }

        // The host hands a refund advice no language, so the note for the admin is written in the default one.
        var used = grant.Granted - grant.Unspent - grant.Refunded;
        return new RefundAdvice(cap, Texts.Get(TextKeys.RefundCreditsUsed, Texts.DefaultLanguage, used, grant.Granted));
    }

    /// <summary>Takes back credits in proportion to what was refunded.</summary>
    /// <param name="context">The refunded invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task RefundedAsync(InvoiceRefundedContext context, CancellationToken ct)
    {
        var lines = CreditLines.From(context.InvoiceId, context.Lines, _settings);
        if (lines.IsEmpty || lines.CreditAmount <= 0)
        {
            return;
        }

        var (owner, purchase) = Keys(context.InvoiceId, context.ClientRef);
        if (await _ai.GetGrantAsync(owner, purchase, ct) is not { } grant)
        {
            _logger.LogInformation("Invoice {InvoiceId} was refunded but its AI credits were never granted; nothing to take back.", context.InvoiceId);
            return;
        }

        var fraction = Math.Min(1m, context.RefundedAmount / lines.CreditAmount);
        var target = Math.Floor(grant.Granted * fraction);
        await _ai.RevokeAsync(owner, purchase, target, ct);
        _logger.LogInformation("AI credits of invoice {InvoiceId} taken back to {Target}.", context.InvoiceId, target);
    }

    /// <summary>Pauses the owner after a lapsed renewal.</summary>
    /// <param name="context">The lapsed invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task LapsedAsync(SubscriptionLapsedContext context, CancellationToken ct)
    {
        if (CreditLines.From(context.InvoiceId, context.Lines, _settings).IsEmpty)
        {
            return;
        }

        var (owner, purchase) = Keys(context.InvoiceId, context.ClientRef);
        await _ai.PauseAsync(owner, purchase, ct);
        _logger.LogInformation("AI credits renewal of invoice {InvoiceId} lapsed; the owner is paused.", context.InvoiceId);
    }

    /// <summary>The owner and purchase reference of an invoice.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="clientRef">The context's client reference.</param>
    /// <returns>The owner and purchase reference.</returns>
    /// <exception cref="InvalidOperationException">The host gave no client reference, which every fulfilment context must carry.</exception>
    private CreditKeys Keys(int invoiceId, string clientRef)
    {
        if (string.IsNullOrWhiteSpace(clientRef))
        {
            throw new InvalidOperationException($"Invoice {invoiceId} came without a client reference; the host sends one with every fulfilment call.");
        }

        return new CreditKeys(
            OwnerRef.FromClientRef(_settings.OwnerPrefix, clientRef),
            string.Create(CultureInfo.InvariantCulture, $"{_settings.OwnerPrefix}-inv-{invoiceId}"));
    }
}
