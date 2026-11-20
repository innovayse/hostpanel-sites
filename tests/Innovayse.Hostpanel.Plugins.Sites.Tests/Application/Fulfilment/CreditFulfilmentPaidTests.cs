using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using static Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment.FulfilmentTestData;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>A paid invoice with AI credits grants them to the client's owner, once per invoice, and resumes a paused owner.</summary>
public sealed class CreditFulfilmentPaidTests
{
    /// <summary>An the AI service that grants credits and resumes owners.</summary>
    /// <returns>The scripted upstream.</returns>
    private static FakeHttp Ai() => new FakeHttp()
        .On(HttpMethod.Post, "/internal/sites/credits/grant", HttpStatusCode.OK, Grant(200, 200))
        .On(HttpMethod.Post, "/internal/sites/owners/resume", HttpStatusCode.NoContent);

    /// <summary>An invoice without credits calls nothing.</summary>
    [Fact]
    public async Task An_invoice_without_credits_calls_nothing()
    {
        var http = Ai();

        await Create(http).PaidAsync(Paid(HostingLine()), CancellationToken.None);

        http.Requests.Should().BeEmpty();
    }

    /// <summary>Credits are granted to the clients owner under the invoice then the owner is resumed.</summary>
    [Fact]
    public async Task Credits_are_granted_to_the_clients_owner_under_the_invoice_then_the_owner_is_resumed()
    {
        var http = Ai();

        await Create(http).PaidAsync(Paid(CreditsLine(quantity: 2), HostingLine()), CancellationToken.None);

        http.Requests.Select(r => r.PathAndQuery).Should().Equal("/internal/sites/credits/grant", "/internal/sites/owners/resume");
        var grant = JsonDocument.Parse(http.Requests[0].Body).RootElement;
        grant.GetProperty("ownerRef").GetString().Should().Be(Owner);
        grant.GetProperty("credits").GetDecimal().Should().Be(200);
        grant.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
        grant.GetProperty("packageCode").GetString().Should().Be("isites.credits");
        var resume = JsonDocument.Parse(http.Requests[1].Body).RootElement;
        resume.GetProperty("ownerRef").GetString().Should().Be(Owner);
        resume.GetProperty("externalRef").GetString().Should().Be("hp1-inv-7");
    }

    /// <summary>A replay makes the same calls and succeeds.</summary>
    [Fact]
    public async Task A_replay_makes_the_same_calls_and_succeeds()
    {
        var http = Ai();
        var fulfilment = Create(http);

        await fulfilment.PaidAsync(Paid(CreditsLine()), CancellationToken.None);
        await fulfilment.PaidAsync(Paid(CreditsLine()), CancellationToken.None);

        http.Requests.Select(r => r.Body).Should().HaveCount(4);
        http.Requests[2].Body.Should().Be(http.Requests[0].Body);
    }

    /// <summary>A conflict or a failure throws so the host retries and records it.</summary>
    /// <param name="status">The HTTP status the upstream answers with.</param>
    /// <param name="body">The upstream's error body, or null for none.</param>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "{\"type\":\"CREDIT_GRANT_CONFLICT\"}")]
    [InlineData(HttpStatusCode.InternalServerError, null)]
    public async Task A_conflict_or_a_failure_throws_so_the_host_retries_and_records_it(HttpStatusCode status, string? body)
    {
        var http = new FakeHttp().On(HttpMethod.Post, "/internal/sites/credits/grant", status, body);

        var act = () => Create(http).PaidAsync(Paid(CreditsLine()), CancellationToken.None);

        await act.Should().ThrowAsync<UpstreamException>();
    }

    /// <summary>A context without a client reference throws instead of granting to nobody.</summary>
    [Fact]
    public async Task A_context_without_a_client_reference_throws_instead_of_granting_to_nobody()
    {
        var http = Ai();
        var context = Paid(CreditsLine()) with { ClientRef = string.Empty };

        var act = () => Create(http).PaidAsync(context, CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("Invoice 7").And.NotContain("SDK");
        http.Requests.Should().BeEmpty();
    }

    /// <summary>The entry point with invalid settings throws naming the field never silently done.</summary>
    [Fact]
    public async Task The_entry_point_with_invalid_settings_throws_naming_the_field_never_silently_done()
    {
        var values = PluginSettingsTests.Valid();
        values["integration:innovayse-sites:aiApiBaseUrl"] = "nope";
        var http = Ai();
        var plugin = new SitesPlugin(PluginSettingsTests.Config(values), http, NullLogger<SitesPlugin>.Instance, TimeProvider.System);

        var act = () => plugin.OnInvoicePaidAsync(Paid(CreditsLine()), CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("aiApiBaseUrl");
        http.Requests.Should().BeEmpty();
    }

    /// <summary>The entry point grants through the configured service.</summary>
    [Fact]
    public async Task The_entry_point_grants_through_the_configured_service()
    {
        var http = Ai();
        var plugin = new SitesPlugin(PluginSettingsTests.Config(PluginSettingsTests.Valid()), http, NullLogger<SitesPlugin>.Instance, TimeProvider.System);

        await plugin.OnInvoicePaidAsync(Paid(CreditsLine()), CancellationToken.None);

        http.Requests.Should().HaveCount(2);
        http.Requests[0].Headers["X-Service-Key"].Should().Be(PluginSettingsTests.AiKey);
    }
}
