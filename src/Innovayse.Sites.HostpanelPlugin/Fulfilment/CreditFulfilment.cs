using System.Globalization;
using Innovayse.SDK.Plugins.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Owners;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using Microsoft.Extensions.Logging;

namespace Innovayse.Sites.HostpanelPlugin.Fulfilment;

/// <summary>
/// What happens to AI credits when the host tells the plugin about an invoice. Credits belong to the client: the owner
/// is <see cref="OwnerRef.FromClientRef"/> of the context's <c>ClientRef</c>, the purchase is keyed
/// <c>{prefix}-inv-{invoiceId}</c>, and every call is idempotent on it, as the host's at-least-once delivery needs.
/// </summary>
/// <remarks>
/// <para>
/// Paid: grant <c>Σ credits × quantity</c> of the credits lines, then resume the owner (a payment made after a lapse
/// ends the pause; innovayse-ai ignores an older one).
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
    /// <summary>The settings.</summary>
    private readonly PluginSettings _settings;

    /// <summary>innovayse-ai.</summary>
    private readonly AiSitesApi _ai;

    /// <summary>Logger; handed invoice ids only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CreditFulfilment"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ai">innovayse-ai.</param>
    /// <param name="logger">Logger.</param>
    public CreditFulfilment(PluginSettings settings, AiSitesApi ai, ILogger logger)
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
        ArgumentNullException.ThrowIfNull(context);
        var lines = CreditLines.From(context.InvoiceId, context.Lines, _settings);
        if (lines.IsEmpty)
        {
            return;
        }

        var (owner, purchase) = Keys(context.InvoiceId, context.ClientRef);
        await _ai.GrantAsync(owner, lines.Credits, purchase, lines.PackageCode, ct);
        await _ai.ResumeAsync(owner, purchase, ct);
        _logger.LogInformation("AI credits of invoice {InvoiceId} granted: {Credits}.", context.InvoiceId, lines.Credits);
    }

    /// <summary>Caps a refund by the credits still unused.</summary>
    /// <param name="context">The refund asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The advice.</returns>
    public async Task<RefundAdvice> AdviseAsync(RefundAdviceContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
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
        return cap >= context.RequestedAmount
            ? allowed
            : new RefundAdvice(cap, string.Create(
                CultureInfo.InvariantCulture,
                $"AI credits already used: {grant.Granted - grant.Unspent - grant.Refunded:0.##} of {grant.Granted:0.##}."));
    }

    /// <summary>Takes back credits in proportion to what was refunded.</summary>
    /// <param name="context">The refunded invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task RefundedAsync(InvoiceRefundedContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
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
        ArgumentNullException.ThrowIfNull(context);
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
    /// <exception cref="InvalidOperationException">The host gave no client reference (an SDK before 1.5).</exception>
    private (string Owner, string Purchase) Keys(int invoiceId, string clientRef)
    {
        if (string.IsNullOrWhiteSpace(clientRef))
        {
            throw new InvalidOperationException($"Invoice {invoiceId} came without a client reference; the host must be on SDK 1.5 or later.");
        }

        return (OwnerRef.FromClientRef(_settings.OwnerPrefix, clientRef),
            string.Create(CultureInfo.InvariantCulture, $"{_settings.OwnerPrefix}-inv-{invoiceId}"));
    }
}
