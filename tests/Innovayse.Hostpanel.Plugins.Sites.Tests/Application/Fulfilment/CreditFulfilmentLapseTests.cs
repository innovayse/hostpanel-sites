using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using static Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment.FulfilmentTestData;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>A lapsed AI credits renewal pauses the client's owner in the AI service.</summary>
public sealed class CreditFulfilmentLapseTests
{
    /// <summary>A lapsed credits renewal pauses the owner and a replay pauses again.</summary>
    [Fact]
    public async Task A_lapsed_credits_renewal_pauses_the_owner_and_a_replay_pauses_again()
    {
        var http = new FakeHttp().On(HttpMethod.Post, "/internal/sites/owners/pause", HttpStatusCode.NoContent);
        var fulfilment = Create(http);

        await fulfilment.LapsedAsync(Lapsed(CreditsLine()), CancellationToken.None);
        await fulfilment.LapsedAsync(Lapsed(CreditsLine()), CancellationToken.None);

        http.Requests.Should().HaveCount(2).And.OnlyContain(r => r.PathAndQuery == "/internal/sites/owners/pause");
        var body = JsonDocument.Parse(http.Requests[0].Body).RootElement;
        body.GetProperty("ownerRef").GetString().Should().Be(Owner);
        body.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
    }

    /// <summary>A lapse without credits lines does nothing.</summary>
    [Fact]
    public async Task A_lapse_without_credits_lines_does_nothing()
    {
        var http = new FakeHttp();

        await Create(http).LapsedAsync(Lapsed(HostingLine()), CancellationToken.None);

        http.Requests.Should().BeEmpty();
    }

    /// <summary>A failure throws.</summary>
    [Fact]
    public async Task A_failure_throws()
    {
        var http = new FakeHttp().On(HttpMethod.Post, "/internal/sites/owners/pause", HttpStatusCode.BadGateway);

        var act = () => Create(http).LapsedAsync(Lapsed(CreditsLine()), CancellationToken.None);

        await act.Should().ThrowAsync<UpstreamException>();
    }
}
