using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary><see cref="CreditLines"/>: which invoice lines are AI credits, how many credits they carry, and what the rest cost.</summary>
public sealed class CreditLinesTests
{
    /// <summary>The valid test settings, read.</summary>
    /// <returns>The settings.</returns>
    private static PluginSettings Settings() => PluginSettingsReader.Read(PluginSettingsTests.Config(PluginSettingsTests.Valid())).Settings!;

    /// <summary>A monthly USD invoice line.</summary>
    /// <param name="productId">The hostpanel product the line bills.</param>
    /// <param name="sku">The product's SKU, or null.</param>
    /// <param name="metadata">The product's metadata JSON carrying its credits, or null.</param>
    /// <param name="quantity">How many units the line bills.</param>
    /// <param name="amount">The line's total in USD.</param>
    /// <returns>The line.</returns>
    private static FulfilmentLine Line(int productId, string? sku, string? metadata, int quantity, decimal amount) =>
        new(productId, sku, metadata, quantity, amount, "USD", PluginBillingCycle.Monthly);

    /// <summary>A line counts by sku in any case or by product id and carries credits times quantity.</summary>
    [Fact]
    public void A_line_counts_by_sku_in_any_case_or_by_product_id_and_carries_credits_times_quantity()
    {
        var lines = CreditLines.From(7, [
            Line(99, "ISITES.CREDITS", "{\"credits\":1000}", 2, 20m),
            Line(6, null, "{\"credits\":500}", 1, 10m),
            Line(4, "isites.prod", null, 1, 5m),
        ], Settings());

        lines.IsEmpty.Should().BeFalse();
        lines.Credits.Should().Be(2500);
        lines.CreditAmount.Should().Be(30m);
        lines.OtherAmount.Should().Be(5m);
        lines.PackageCode.Should().Be("isites.credits");
    }

    /// <summary>An invoice without a credit line is empty.</summary>
    [Fact]
    public void An_invoice_without_a_credit_line_is_empty()
    {
        var lines = CreditLines.From(7, [Line(4, "isites.prod", null, 1, 5m)], Settings());

        lines.IsEmpty.Should().BeTrue();
        lines.Credits.Should().Be(0);
        lines.OtherAmount.Should().Be(5m);
    }

    /// <summary>A credit line without a positive whole credits value throws naming invoice and product.</summary>
    /// <param name="metadata">The product metadata JSON carrying a bad credits value, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"credits\":0}")]
    [InlineData("{\"credits\":-5}")]
    [InlineData("{\"credits\":1.5}")]
    [InlineData("{\"credits\":\"100\"}")]
    [InlineData("not json")]
    public void A_credit_line_without_a_positive_whole_credits_value_throws_naming_invoice_and_product(string? metadata)
    {
        var act = () => CreditLines.From(7, [Line(99, "isites.credits", metadata, 1, 10m)], Settings());

        act.Should().Throw<InvalidOperationException>().WithMessage("*invoice 7*product 99*");
    }
}
