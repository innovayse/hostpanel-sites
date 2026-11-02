using System.Text.Json;
using Innovayse.SDK.Plugins.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Settings;

namespace Innovayse.Sites.HostpanelPlugin.Fulfilment;

/// <summary>
/// The AI credits an invoice carries: a line is a credits line when its SKU is the configured credits SKU (any case, as
/// the host normalises SKUs) or its product is one of the configured credits products; it carries
/// <c>metadata.credits × quantity</c>. The amounts of the credits lines and of every other product line are kept for
/// the refund rules.
/// </summary>
/// <param name="Credits">The credits of all credits lines.</param>
/// <param name="CreditAmount">What the credits lines cost.</param>
/// <param name="OtherAmount">What the other product lines cost.</param>
/// <param name="PackageCode">The package the grant is recorded as: the SKU of the first credits line, or the configured SKU.</param>
internal sealed record CreditLines(long Credits, decimal CreditAmount, decimal OtherAmount, string PackageCode)
{
    /// <summary>Gets a value indicating whether the invoice carries no credits line.</summary>
    public bool IsEmpty => Credits == 0;

    /// <summary>Reads an invoice's lines.</summary>
    /// <param name="invoiceId">The invoice, for the error.</param>
    /// <param name="lines">Its product lines.</param>
    /// <param name="settings">The credits SKU and products.</param>
    /// <returns>The credits and amounts.</returns>
    /// <exception cref="InvalidOperationException">
    /// A credits line has no positive whole <c>credits</c> in its metadata: the product is misconfigured, and the host
    /// keeps retrying and shows the failure until an admin fixes it.
    /// </exception>
    public static CreditLines From(int invoiceId, IReadOnlyList<FulfilmentLine> lines, PluginSettings settings)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(settings);

        long credits = 0;
        decimal creditAmount = 0m, otherAmount = 0m;
        string? package = null;
        foreach (var line in lines)
        {
            var isCredits = string.Equals(line.Sku?.Trim(), settings.CreditsSku, StringComparison.OrdinalIgnoreCase)
                || settings.CreditsProductIds.Contains(line.ProductId);
            if (!isCredits)
            {
                otherAmount += line.Amount;
                continue;
            }

            credits += PerUnit(invoiceId, line) * line.Quantity;
            creditAmount += line.Amount;
            package ??= line.Sku?.Trim().ToLowerInvariant();
        }

        return new CreditLines(credits, creditAmount, otherAmount, package ?? settings.CreditsSku);
    }

    /// <summary>The credits one unit of a line carries.</summary>
    /// <param name="invoiceId">The invoice, for the error.</param>
    /// <param name="line">The line.</param>
    /// <returns>The credits.</returns>
    /// <exception cref="InvalidOperationException">The metadata has no positive whole <c>credits</c>.</exception>
    private static long PerUnit(int invoiceId, FulfilmentLine line)
    {
        try
        {
            using var document = JsonDocument.Parse(line.Metadata ?? string.Empty);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("credits", out var value)
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetInt64(out var credits)
                && credits > 0)
            {
                return credits;
            }
        }
        catch (JsonException)
        {
            // Falls through to the error below.
        }

        throw new InvalidOperationException(
            $"The AI credits line of invoice {invoiceId}, product {line.ProductId}, has no positive whole \"credits\" in its metadata.");
    }
}
