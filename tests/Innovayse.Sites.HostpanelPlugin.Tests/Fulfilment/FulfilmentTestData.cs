using Innovayse.SDK.Plugins.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Fulfilment;
using Innovayse.Sites.HostpanelPlugin.Owners;
using Innovayse.Sites.HostpanelPlugin.Settings;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Tests.Settings;
using Innovayse.Sites.HostpanelPlugin.Upstream;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Fulfilment;

/// <summary>Invoices, lines and a <see cref="CreditFulfilment"/> over a fake innovayse-ai.</summary>
public static class FulfilmentTestData
{
    public const string ClientRef = "Zq-8_client-ref";

    public static string Owner => OwnerRef.FromClientRef("hp1", ClientRef);

    public static FulfilmentLine CreditsLine(decimal amount = 10m, int quantity = 1) =>
        new(6, "isites.credits", "{\"credits\":100}", quantity, amount, "USD", "monthly");

    public static FulfilmentLine HostingLine(decimal amount = 5m) => new(4, "isites.prod", null, 1, amount, "USD", "monthly");

    public static InvoicePaidContext Paid(params FulfilmentLine[] lines) =>
        new(7, 42, null, lines, "tx-1", DateTimeOffset.UnixEpoch) { ClientRef = ClientRef };

    public static RefundAdviceContext Advice(decimal requested, params FulfilmentLine[] lines) =>
        new(7, 42, null, lines, requested, "USD") { ClientRef = ClientRef };

    public static InvoiceRefundedContext Refunded(decimal refunded, params FulfilmentLine[] lines) =>
        new(7, 42, null, lines, refunded, "USD", "rf-1", DateTimeOffset.UnixEpoch) { ClientRef = ClientRef };

    public static SubscriptionLapsedContext Lapsed(params FulfilmentLine[] lines) =>
        new(7, 42, null, lines, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch) { ClientRef = ClientRef };

    public static string Grant(decimal granted, decimal unspent) =>
        $"{{\"externalRef\":\"hp1-inv-7\",\"packageCode\":\"isites.credits\",\"granted\":{granted},\"spent\":{granted - unspent},\"unspent\":{unspent},\"refunded\":0,\"isRefunded\":false}}";

    internal static PluginSettings Settings() => PluginSettings.Read(PluginSettingsTests.Config(PluginSettingsTests.Valid())).Settings!;

    internal static CreditFulfilment Create(FakeHttp http) =>
        new(Settings(), new AiSitesApi(http, Settings().AiApi), NullLogger.Instance);
}
