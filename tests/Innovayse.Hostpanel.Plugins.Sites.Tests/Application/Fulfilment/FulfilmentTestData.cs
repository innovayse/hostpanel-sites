using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;

/// <summary>Invoices, lines and a <see cref="CreditFulfilment"/> over a fake the AI service.</summary>
public static class FulfilmentTestData
{
    /// <summary>The plugin-scoped client reference of the test client.</summary>
    public const string ClientRef = "Zq-8_client-ref";

    /// <summary>The test client's owner reference under the <c>hp1</c> prefix.</summary>
    public static string Owner => OwnerRef.FromClientRef("hp1", ClientRef);

    /// <summary>An AI credits invoice line (product 6).</summary>
    /// <param name="amount">The line's total in USD.</param>
    /// <param name="quantity">How many credit packages the line bills.</param>
    /// <returns>The line.</returns>
    public static FulfilmentLine CreditsLine(decimal amount = 10m, int quantity = 1) =>
        new(6, "isites.credits", "{\"credits\":100}", quantity, amount, "USD", PluginBillingCycle.Monthly);

    /// <summary>A live hosting invoice line (product 4), which carries no credits.</summary>
    /// <param name="amount">The line's total in USD.</param>
    /// <returns>The line.</returns>
    public static FulfilmentLine HostingLine(decimal amount = 5m) => new(4, "isites.prod", null, 1, amount, "USD", PluginBillingCycle.Monthly);

    /// <summary>Invoice 7 of the test client, paid.</summary>
    /// <param name="lines">The invoice's lines.</param>
    /// <returns>The paid context.</returns>
    public static InvoicePaidContext Paid(params FulfilmentLine[] lines) =>
        new(7, 42, ClientRef, null, lines, "tx-1", DateTimeOffset.UnixEpoch);

    /// <summary>The host asking how much of invoice 7 may be refunded.</summary>
    /// <param name="requested">The refund amount asked for, in USD.</param>
    /// <param name="lines">The invoice's lines.</param>
    /// <returns>The advice context.</returns>
    public static RefundAdviceContext Advice(decimal requested, params FulfilmentLine[] lines) =>
        new(7, 42, ClientRef, null, lines, requested, "USD");

    /// <summary>Invoice 7 of the test client, refunded.</summary>
    /// <param name="refunded">The total refunded so far, in USD.</param>
    /// <param name="lines">The invoice's lines.</param>
    /// <returns>The refunded context.</returns>
    public static InvoiceRefundedContext Refunded(decimal refunded, params FulfilmentLine[] lines) =>
        new(7, 42, ClientRef, null, lines, refunded, "USD", "rf-1", DateTimeOffset.UnixEpoch);

    /// <summary>The test client's subscription renewal on invoice 7, lapsed.</summary>
    /// <param name="lines">The lines of the renewal invoice.</param>
    /// <returns>The lapsed context.</returns>
    public static SubscriptionLapsedContext Lapsed(params FulfilmentLine[] lines) =>
        new(7, 42, ClientRef, null, lines, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    /// <summary>Invoice 7's credit grant as the AI service answers it.</summary>
    /// <param name="granted">Credits the grant gave.</param>
    /// <param name="unspent">Credits of the grant not spent yet.</param>
    /// <returns>The JSON.</returns>
    public static string Grant(decimal granted, decimal unspent) =>
        $"{{\"externalRef\":\"hp1-inv-7\",\"packageCode\":\"isites.credits\",\"granted\":{granted},\"spent\":{granted - unspent},\"unspent\":{unspent},\"refunded\":0,\"isRefunded\":false}}";

    /// <summary>The valid test settings, read.</summary>
    /// <returns>The settings.</returns>
    internal static PluginSettings Settings() => PluginSettingsReader.Read(PluginSettingsTests.Config(PluginSettingsTests.Valid())).Settings!;

    /// <summary>The credit fulfilment over the valid settings.</summary>
    /// <param name="http">The fake the AI service it calls.</param>
    /// <returns>The fulfilment.</returns>
    internal static CreditFulfilment Create(FakeHttp http) =>
        new(Settings(), new AiSitesApi(http, Settings().AiApi, TimeProvider.System), NullLogger.Instance);
}
