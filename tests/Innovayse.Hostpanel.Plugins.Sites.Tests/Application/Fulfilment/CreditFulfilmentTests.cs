using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>Paid and refunded credit packs.</summary>
public sealed class CreditFulfilmentTests
{
    /// <summary>A pack line of 500 credits, twice, for 20.</summary>
    private static readonly FulfilmentLine Pack = new(7, "INNOVAYSE-SITES:CREDITS-500", "{\"credits\":500}", 2, 20m, "USD", null);

    /// <summary>A line of another product.</summary>
    private static readonly FulfilmentLine Hosting = new(4, "isites.prod", null, 1, 5m, "USD", null);

    /// <summary>A connected world whose AI service takes grants and refunds.</summary>
    /// <param name="takeable">The most the service takes back of a grant in all.</param>
    /// <returns>The world.</returns>
    private static Calls World(int takeable = int.MaxValue)
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Post, "/v1/key/panel/clients/", (request, _) => Task.FromResult(FakeHttp.Json(
            HttpStatusCode.OK,
            request.Url.AbsolutePath.EndsWith("/refund", StringComparison.Ordinal)
                ? PanelJson.Refund(Math.Min(takeable, JsonDocument.Parse(request.Body).RootElement.GetProperty("credits").GetInt32()))
                : "{}")));
        return world;
    }

    /// <summary>Scripts what the AI service says of the client's grant and of the client.</summary>
    /// <param name="world">The world.</param>
    /// <param name="unspent">The credits of 1000 not used.</param>
    /// <param name="held">The credits running turns hold.</param>
    private static void Holds(Calls world, int unspent, int held = 0) =>
        world.Http.On(HttpMethod.Get, "/v1/key/panel/clients/", (request, _) => Task.FromResult(FakeHttp.Json(
            HttpStatusCode.OK,
            request.Url.AbsolutePath.Contains("/grants/", StringComparison.Ordinal)
                ? PanelJson.Grant(1000, unspent)
                : PanelJson.Client(world.Owner, unspent - held))));

    /// <summary>A paid invoice.</summary>
    /// <param name="lines">Its lines.</param>
    /// <returns>The context.</returns>
    private static InvoicePaidContext Paid(params FulfilmentLine[] lines) =>
        new(42, 1, Calls.TestClientRef, null, lines, null, DateTimeOffset.UnixEpoch);

    /// <summary>A refunded invoice of a total, its packs and whatever else the host does not show.</summary>
    /// <param name="refunded">The money refunded so far.</param>
    /// <param name="total">The invoice total.</param>
    /// <returns>The context.</returns>
    private static InvoiceRefundedContext Refunded(decimal refunded, decimal total = 20m) =>
        new(42, 1, Calls.TestClientRef, null, [Pack], refunded, "USD", null, DateTimeOffset.UnixEpoch) { InvoiceTotal = total };

    /// <summary>A paid pack grants credits times quantity to the owner of the client's chat, the same every delivery.</summary>
    [Fact]
    public async Task A_paid_pack_grants_its_credits_with_a_stable_reference()
    {
        var world = World();
        var plugin = world.Plugin();

        await plugin.OnInvoicePaidAsync(Paid(Pack, Hosting), CancellationToken.None);
        await plugin.OnInvoicePaidAsync(Paid(Pack, Hosting), CancellationToken.None);

        world.Http.Requests.Should().HaveCount(2);
        world.Http.Requests.Select(r => r.Body).Distinct().Should().ContainSingle();
        var sent = world.Http.Requests[0];
        sent.Url.AbsolutePath.Should().Be($"/v1/key/panel/clients/{Uri.EscapeDataString(world.Owner)}/grants");
        var body = JsonDocument.Parse(sent.Body).RootElement;
        body.GetProperty("credits").GetInt32().Should().Be(1000);
        body.GetProperty("kind").GetString().Should().Be("purchase");
        body.GetProperty("reference").GetString().Should().Be($"invoice-42-7-{OwnerRef.Hash(world.Owner)[..12]}");
    }

    /// <summary>An invoice without a pack needs nothing, not even a connection.</summary>
    [Fact]
    public async Task An_invoice_without_a_pack_does_nothing()
    {
        var world = new Calls();

        await world.Plugin().OnInvoicePaidAsync(Paid(Hosting), CancellationToken.None);

        world.Http.Requests.Should().BeEmpty();
    }

    /// <summary>A pack paid while the panel is not connected, or while the AI service fails, throws to be delivered again.</summary>
    /// <param name="connected">Whether the panel is connected.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_delivery_that_cannot_be_made_throws(bool connected)
    {
        var world = new Calls();
        if (connected)
        {
            world.Connect().Http.On(HttpMethod.Post, "/v1/key/panel/clients/", HttpStatusCode.ServiceUnavailable, "{}");
        }

        var act = () => world.Plugin().OnInvoicePaidAsync(Paid(Pack), CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
    }

    /// <summary>A delivery repeated after the owner changed the pack is done: the credits granted first stand.</summary>
    [Fact]
    public async Task A_delivery_already_granted_with_another_amount_is_done()
    {
        var world = new Calls().Connect();
        world.Http.On(HttpMethod.Post, "/v1/key/panel/clients/", HttpStatusCode.Conflict, "{}");

        var act = () => world.Plugin().OnInvoicePaidAsync(Paid(Pack), CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    /// <summary>A refund is capped at the invoice total less the money of the credits used.</summary>
    /// <param name="unspent">The credits not used.</param>
    /// <param name="held">The credits running turns hold, which count as used.</param>
    /// <param name="expected">The most that may be refunded of 25.</param>
    [Theory]
    [InlineData(1000, 0, 25)]
    [InlineData(500, 0, 15)]
    [InlineData(0, 0, 5)]
    [InlineData(1000, 500, 15)]
    public async Task A_refund_is_capped_at_the_unused_credits(int unspent, int held, int expected)
    {
        var world = World();
        Holds(world, unspent, held);

        var advice = await world.Plugin().AdviseRefundAsync(Advice(25m, total: 25m), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(expected);
    }

    /// <summary>The reason of a cap is written in the language of the admin who refunds.</summary>
    [Fact]
    public async Task The_reason_of_a_cap_is_in_the_admins_language()
    {
        var world = World();
        Holds(world, 500);

        var advice = await world.Plugin().AdviseRefundAsync(
            Advice(25m, total: 25m) with { Language = "hy" }, CancellationToken.None);

        advice.Reason.Should().Be(Texts.Get(TextKeys.RefundUsedCredits, "hy"));
    }

    /// <summary>
    /// The used credits are priced with tax, lines the plugin is not shown stay refundable, and what earlier refunds
    /// returned comes off.
    /// </summary>
    /// <param name="alreadyRefunded">The money returned before.</param>
    /// <param name="expected">The most that may be refunded now.</param>
    [Theory]
    [InlineData(0, 24)]
    [InlineData(14, 10)]
    [InlineData(30, 0)]
    public async Task The_cap_counts_tax_unseen_lines_and_earlier_refunds(int alreadyRefunded, int expected)
    {
        var world = World();
        Holds(world, 500);

        // A pack of 20 and a domain of 10 the plugin is not shown, both with 20% tax.
        var advice = await world.Plugin().AdviseRefundAsync(
            Advice(36m, total: 36m, refunded: alreadyRefunded, taxRate: 20m), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(expected);
    }

    /// <summary>A refund takes back the same share of the credits as of the invoice total, as a cumulative target.</summary>
    [Fact]
    public async Task A_refund_takes_back_the_same_share_of_the_credits()
    {
        var world = World();
        Holds(world, 1000);

        await world.Plugin().OnInvoiceRefundedAsync(Refunded(5m), CancellationToken.None);
        await world.Plugin().OnInvoiceRefundedAsync(Refunded(20m), CancellationToken.None);
        await world.Plugin().OnInvoiceRefundedAsync(Refunded(20m, total: 40m), CancellationToken.None);

        world.Http.Requests.Where(r => r.Method == HttpMethod.Post)
            .Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("credits").GetInt32())
            .Should().Equal(250, 1000, 500);
    }

    /// <summary>
    /// Of an invoice paid with 40 of account credit and 10 of money, a refund of the 10 takes back a fifth of the credits,
    /// and 200 used credits of 1000 leave the whole 10 refundable.
    /// </summary>
    [Fact]
    public async Task Account_credit_counts_as_money_the_client_gave()
    {
        var world = World();
        Holds(world, 800);
        var pack = Pack with { Amount = 50m };

        var advice = await world.Plugin().AdviseRefundAsync(
            Advice(10m, total: 10m) with { Lines = [pack], AccountCredit = 40m }, CancellationToken.None);
        await world.Plugin().OnInvoiceRefundedAsync(
            Refunded(10m, total: 10m) with { Lines = [pack], AccountCredit = 40m }, CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(10m);
        world.Http.Requests.Where(r => r.Method == HttpMethod.Post)
            .Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("credits").GetInt32())
            .Should().Equal(200);
    }

    /// <summary>
    /// Money a used-up pack cannot give back is taken from the unused credits of the invoice's other pack, and a repeated
    /// delivery asks for the same.
    /// </summary>
    [Fact]
    public async Task A_refund_takes_a_used_packs_share_from_the_other_pack()
    {
        var world = World();
        var other = Pack with { ProductId = 8, Sku = "INNOVAYSE-SITES:CREDITS-501" };
        world.Http.On(HttpMethod.Get, "/v1/key/panel/clients/", (request, _) => Task.FromResult(FakeHttp.Json(
            HttpStatusCode.OK, PanelJson.Grant(1000, request.Url.AbsolutePath.Contains("invoice-42-7-", StringComparison.Ordinal) ? 0 : 1000))));
        var refunded = Refunded(20m, total: 40m) with { Lines = [Pack, other] };

        await world.Plugin().OnInvoiceRefundedAsync(refunded, CancellationToken.None);

        world.Http.Requests.Where(r => r.Method == HttpMethod.Post)
            .Select(r => (r.Url.AbsolutePath.Contains("invoice-42-8-", StringComparison.Ordinal), JsonDocument.Parse(r.Body).RootElement.GetProperty("credits").GetInt32()))
            .Should().Equal((false, 500), (true, 1000));
    }

    /// <summary>A refund of credits a running turn holds is not done: the delivery throws to be repeated.</summary>
    [Fact]
    public async Task A_refund_of_held_credits_is_tried_again()
    {
        var world = World(takeable: 400);
        Holds(world, 1000, held: 600);

        var act = () => world.Plugin().OnInvoiceRefundedAsync(Refunded(20m), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>Credits already used cannot come back, so taking all the unused ones finishes the refund.</summary>
    [Fact]
    public async Task A_refund_that_took_every_unused_credit_is_done()
    {
        var world = World(takeable: 200);
        Holds(world, 200);

        var act = () => world.Plugin().OnInvoiceRefundedAsync(Refunded(20m), CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    /// <summary>A refund advice request for the pack's invoice.</summary>
    /// <param name="requested">The money asked for.</param>
    /// <param name="total">The invoice total.</param>
    /// <param name="refunded">The money returned before.</param>
    /// <param name="taxRate">The tax rate in percent.</param>
    /// <returns>The context.</returns>
    private static RefundAdviceContext Advice(decimal requested, decimal total, decimal refunded = 0m, decimal taxRate = 0m) =>
        new(42, 1, Calls.TestClientRef, null, [Pack], requested, "USD")
        {
            InvoiceTotal = total,
            AmountRefunded = refunded,
            TaxRate = taxRate,
        };
}
