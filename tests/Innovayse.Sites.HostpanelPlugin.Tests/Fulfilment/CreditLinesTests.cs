using Innovayse.SDK.Plugins.Enums;
using Innovayse.SDK.Plugins.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment;

/// <summary><see cref="CreditLines"/>: which invoice lines are AI credits, how many credits they carry, and what the rest cost.</summary>
public sealed class CreditLinesTests
{
    private static PluginSettings Settings() => PluginSettings.Read(PluginSettingsTests.Config(PluginSettingsTests.Valid())).Settings!;

    private static FulfilmentLine Line(int productId, string? sku, string? metadata, int quantity, decimal amount) =>
        new(productId, sku, metadata, quantity, amount, "USD", PluginBillingCycle.Monthly);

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

    [Fact]
    public void An_invoice_without_a_credit_line_is_empty()
    {
        var lines = CreditLines.From(7, [Line(4, "isites.prod", null, 1, 5m)], Settings());

        lines.IsEmpty.Should().BeTrue();
        lines.Credits.Should().Be(0);
        lines.OtherAmount.Should().Be(5m);
    }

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
