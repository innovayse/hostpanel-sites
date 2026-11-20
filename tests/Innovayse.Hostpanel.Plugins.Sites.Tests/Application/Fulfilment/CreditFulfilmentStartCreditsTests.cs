using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using static Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment.FulfilmentTestData;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>
/// A <c>startCredits</c> product (41:500 here) grants its credits once per client: the purchase key is the same on every
/// invoice of that client and product, and the AI service grants a key once, so a renewal or a replay adds nothing.
/// </summary>
public sealed class CreditFulfilmentStartCreditsTests
{
    /// <summary>An the AI service that grants and resumes.</summary>
    /// <returns>The fake.</returns>
    private static FakeHttp Ai() => new FakeHttp()
        .On(HttpMethod.Post, "/internal/sites/credits/grant", HttpStatusCode.OK, Grant(500, 500))
        .On(HttpMethod.Post, "/internal/sites/owners/resume", HttpStatusCode.NoContent);

    /// <summary>The free beta hosting line (product 41), a $0 line.</summary>
    /// <returns>The line.</returns>
    private static FulfilmentLine BetaLine() => new(41, "isites.beta", null, 1, 0m, "USD", PluginBillingCycle.Monthly);

    /// <summary>A paid invoice of the test client.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="lines">Its lines.</param>
    /// <returns>The context.</returns>
    private static InvoicePaidContext PaidInvoice(int invoiceId, params FulfilmentLine[] lines) =>
        new(invoiceId, 42, ClientRef, null, lines, null, DateTimeOffset.UnixEpoch);

    /// <summary>The fulfilment over the valid settings plus <c>startCredits = 41:500</c>.</summary>
    /// <param name="http">The fake the AI service.</param>
    /// <returns>The fulfilment.</returns>
    private static CreditFulfilment Fulfilment(FakeHttp http)
    {
        var values = PluginSettingsTests.Valid();
        values["integration:innovayse-sites:startCredits"] = "41:500";
        var settings = PluginSettingsReader.Read(PluginSettingsTests.Config(values)).Settings!;
        return new CreditFulfilment(settings, new AiSitesApi(http, settings.AiApi, TimeProvider.System), NullLogger.Instance);
    }

    /// <summary>The credits the AI service would add for the grants sent: each purchase key once, as it does.</summary>
    /// <param name="http">The fake.</param>
    /// <returns>The credits added.</returns>
    private static decimal Added(FakeHttp http)
    {
        var keys = new HashSet<string>();
        decimal added = 0;
        foreach (var request in http.Requests.Where(r => r.PathAndQuery == "/internal/sites/credits/grant"))
        {
            var body = JsonDocument.Parse(request.Body).RootElement;
            if (keys.Add(body.GetProperty("externalRef").GetString()!))
            {
                added += body.GetProperty("credits").GetDecimal();
            }
        }

        return added;
    }

    /// <summary>The first invoice grants 500 to the client's owner under the start key, even at $0.</summary>
    [Fact]
    public async Task The_first_invoice_grants_500_even_at_zero()
    {
        var http = Ai();

        await Fulfilment(http).PaidAsync(PaidInvoice(100, BetaLine()), CancellationToken.None);

        http.Requests.Select(r => r.PathAndQuery).Should().Equal("/internal/sites/credits/grant");
        var grant = JsonDocument.Parse(http.Requests[0].Body).RootElement;
        grant.GetProperty("ownerRef").GetString().Should().Be(Owner);
        grant.GetProperty("credits").GetDecimal().Should().Be(500);
        grant.GetProperty("externalRef").GetString().Should().Be($"{Owner}-start-p41");
        grant.GetProperty("packageCode").GetString().Should().Be(CreditFulfilment.StartCreditsPackage);
        Added(http).Should().Be(500);
    }

    /// <summary>A renewal invoice grants nothing more: it carries the same purchase key.</summary>
    [Fact]
    public async Task A_renewal_invoice_grants_nothing_more()
    {
        var http = Ai();
        var fulfilment = Fulfilment(http);

        await fulfilment.PaidAsync(PaidInvoice(100, BetaLine()), CancellationToken.None);
        await fulfilment.PaidAsync(PaidInvoice(101, BetaLine()), CancellationToken.None);

        http.Requests.Should().HaveCount(2);
        http.Requests[1].Body.Should().Be(http.Requests[0].Body);
        Added(http).Should().Be(500, "the renewal adds 0");
    }

    /// <summary>A double delivery of the first invoice grants once.</summary>
    [Fact]
    public async Task A_double_delivery_of_the_first_invoice_grants_once()
    {
        var http = Ai();
        var fulfilment = Fulfilment(http);

        await fulfilment.PaidAsync(PaidInvoice(100, BetaLine()), CancellationToken.None);
        await fulfilment.PaidAsync(PaidInvoice(100, BetaLine()), CancellationToken.None);

        Added(http).Should().Be(500);
    }

    /// <summary>Other products give no start credits; credits lines still grant as before.</summary>
    [Fact]
    public async Task Other_products_give_no_start_credits()
    {
        var http = Ai();

        await Fulfilment(http).PaidAsync(PaidInvoice(7, HostingLine(), CreditsLine()), CancellationToken.None);

        http.Requests.Select(r => r.PathAndQuery).Should().Equal("/internal/sites/credits/grant", "/internal/sites/owners/resume");
        JsonDocument.Parse(http.Requests[0].Body).RootElement.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
    }
}
