using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using static Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment.FulfilmentTestData;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>
/// Refund advice caps a refund by the credits still unused, and a refund takes back credits in proportion to the
/// refunded share of the AI credits lines' amount, as a cumulative target.
/// </summary>
public sealed class CreditFulfilmentRefundTests
{
    /// <summary>An the AI service holding one grant, which it reads and revokes from.</summary>
    /// <param name="granted">Credits the grant gave.</param>
    /// <param name="unspent">Credits of the grant not spent yet.</param>
    /// <returns>The scripted upstream.</returns>
    private static FakeHttp Ai(decimal granted, decimal unspent) => new FakeHttp()
        .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, Grant(granted, unspent))
        .On(HttpMethod.Post, "/internal/sites/credits/revoke", HttpStatusCode.OK, Grant(granted, unspent));

    /// <summary>The cumulative refunded-credits target the plugin sent.</summary>
    /// <param name="http">The upstream the single revoke was sent to.</param>
    /// <returns>The target, in credits.</returns>
    private static decimal Target(FakeHttp http) =>
        JsonDocument.Parse(http.Requests.Single(r => r.Method == HttpMethod.Post).Body).RootElement.GetProperty("refundedCredits").GetDecimal();

    /// <summary>A full refund targets every credit.</summary>
    [Fact]
    public async Task A_full_refund_targets_every_credit()
    {
        var http = Ai(100, 100);

        await Create(http).RefundedAsync(Refunded(10m, CreditsLine(10m)), CancellationToken.None);

        Target(http).Should().Be(100);
        var body = JsonDocument.Parse(http.Requests.Single(r => r.Method == HttpMethod.Post).Body).RootElement;
        body.GetProperty("ownerRef").GetString().Should().Be(Owner);
        body.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
    }

    /// <summary>Partial refunds send the cumulative target and a replay sends the same.</summary>
    [Fact]
    public async Task Partial_refunds_send_the_cumulative_target_and_a_replay_sends_the_same()
    {
        var first = Ai(100, 100);
        var second = Ai(100, 70);
        var replay = Ai(100, 40);

        await Create(first).RefundedAsync(Refunded(3m, CreditsLine(10m)), CancellationToken.None);
        await Create(second).RefundedAsync(Refunded(6m, CreditsLine(10m)), CancellationToken.None);
        await Create(replay).RefundedAsync(Refunded(6m, CreditsLine(10m)), CancellationToken.None);

        Target(first).Should().Be(30);
        Target(second).Should().Be(60);
        Target(replay).Should().Be(60);
    }

    /// <summary>On a mixed invoice the refund is read against the credits lines amount and capped at all credits.</summary>
    [Fact]
    public async Task On_a_mixed_invoice_the_refund_is_read_against_the_credits_lines_amount_and_capped_at_all_credits()
    {
        var half = Ai(100, 100);
        var beyond = Ai(100, 100);

        await Create(half).RefundedAsync(Refunded(5m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);
        await Create(beyond).RefundedAsync(Refunded(15m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);

        Target(half).Should().Be(50);
        Target(beyond).Should().Be(100);
    }

    /// <summary>A refund of an invoice never granted here does nothing.</summary>
    [Fact]
    public async Task A_refund_of_an_invoice_never_granted_here_does_nothing()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        await Create(http).RefundedAsync(Refunded(10m, CreditsLine(10m)), CancellationToken.None);

        http.Requests.Should().ContainSingle(r => r.Method == HttpMethod.Get);
    }

    /// <summary>A refund without credits lines does nothing.</summary>
    [Fact]
    public async Task A_refund_without_credits_lines_does_nothing()
    {
        var http = Ai(100, 100);

        await Create(http).RefundedAsync(Refunded(5m, HostingLine(5m)), CancellationToken.None);

        http.Requests.Should().BeEmpty();
    }

    /// <summary>Advice caps by the unused share of the credits lines plus the other lines.</summary>
    [Fact]
    public async Task Advice_caps_by_the_unused_share_of_the_credits_lines_plus_the_other_lines()
    {
        var http = Ai(100, 30);

        var advice = await Create(http).AdviseAsync(Advice(15m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(8m);
        advice.Reason.Should().Be("AI credits already used: 70 of 100.");
    }

    /// <summary>Advice allows a request within the cap and an invoice never granted here.</summary>
    [Fact]
    public async Task Advice_allows_a_request_within_the_cap_and_an_invoice_never_granted_here()
    {
        var within = Ai(100, 30);
        var unknown = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        var allowed = await Create(within).AdviseAsync(Advice(4m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);
        var ungranted = await Create(unknown).AdviseAsync(Advice(15m, CreditsLine(10m)), CancellationToken.None);

        allowed.Should().Be(new RefundAdvice(4m, null));
        ungranted.Should().Be(new RefundAdvice(15m, null));
    }

    /// <summary>Advice rounds the cap down to the cent.</summary>
    [Fact]
    public async Task Advice_rounds_the_cap_down_to_the_cent()
    {
        var http = Ai(3, 1);

        var advice = await Create(http).AdviseAsync(Advice(10m, CreditsLine(10m)), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(3.33m);
    }

    /// <summary>Advice when innovayse AI is down throws so the host blocks the refund.</summary>
    [Fact]
    public async Task Advice_when_innovayse_ai_is_down_throws_so_the_host_blocks_the_refund()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.ServiceUnavailable);

        var act = () => Create(http).AdviseAsync(Advice(10m, CreditsLine(10m)), CancellationToken.None);

        await act.Should().ThrowAsync<UpstreamException>();
    }
}
