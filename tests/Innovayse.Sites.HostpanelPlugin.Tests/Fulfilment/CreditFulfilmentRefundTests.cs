using System.Net;
using System.Text.Json;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using static Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment.FulfilmentTestData;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment;

/// <summary>
/// Refund advice caps a refund by the credits still unused, and a refund takes back credits in proportion to the
/// refunded share of the AI credits lines' amount, as a cumulative target.
/// </summary>
public sealed class CreditFulfilmentRefundTests
{
    private static FakeHttp Ai(decimal granted, decimal unspent) => new FakeHttp()
        .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, Grant(granted, unspent))
        .On(HttpMethod.Post, "/internal/sites/credits/revoke", HttpStatusCode.OK, Grant(granted, unspent));

    private static decimal Target(FakeHttp http) =>
        JsonDocument.Parse(http.Requests.Single(r => r.Method == HttpMethod.Post).Body).RootElement.GetProperty("refundedCredits").GetDecimal();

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

    [Fact]
    public async Task A_refund_of_an_invoice_never_granted_here_does_nothing()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        await Create(http).RefundedAsync(Refunded(10m, CreditsLine(10m)), CancellationToken.None);

        http.Requests.Should().ContainSingle(r => r.Method == HttpMethod.Get);
    }

    [Fact]
    public async Task A_refund_without_credits_lines_does_nothing()
    {
        var http = Ai(100, 100);

        await Create(http).RefundedAsync(Refunded(5m, HostingLine(5m)), CancellationToken.None);

        http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Advice_caps_by_the_unused_share_of_the_credits_lines_plus_the_other_lines()
    {
        var http = Ai(100, 30);

        var advice = await Create(http).AdviseAsync(Advice(15m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(8m);
        advice.Reason.Should().Contain("70").And.Contain("100");
    }

    [Fact]
    public async Task Advice_allows_a_request_within_the_cap_and_an_invoice_never_granted_here()
    {
        var within = Ai(100, 30);
        var unknown = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.NotFound, "{\"type\":\"CREDIT_GRANT_NOT_FOUND\"}");

        var allowed = await Create(within).AdviseAsync(Advice(4m, CreditsLine(10m), HostingLine(5m)), CancellationToken.None);
        var ungranted = await Create(unknown).AdviseAsync(Advice(15m, CreditsLine(10m)), CancellationToken.None);

        allowed.Should().Be(new SDK.Plugins.Fulfilment.RefundAdvice(4m, null));
        ungranted.Should().Be(new SDK.Plugins.Fulfilment.RefundAdvice(15m, null));
    }

    [Fact]
    public async Task Advice_rounds_the_cap_down_to_the_cent()
    {
        var http = Ai(3, 1);

        var advice = await Create(http).AdviseAsync(Advice(10m, CreditsLine(10m)), CancellationToken.None);

        advice.MaxRefundableAmount.Should().Be(3.33m);
    }

    [Fact]
    public async Task Advice_when_innovayse_ai_is_down_throws_so_the_host_blocks_the_refund()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.ServiceUnavailable);

        var act = () => Create(http).AdviseAsync(Advice(10m, CreditsLine(10m)), CancellationToken.None);

        await act.Should().ThrowAsync<UpstreamException>();
    }
}
