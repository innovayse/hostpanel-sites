using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// The owner's selling settings on the admin overview: credit packs, kept as the plugin's offers in the host's catalogue
/// with their credits in the offer metadata, the welcome gift and the low balance threshold.
/// </summary>
internal sealed partial class SellingRoutes
{
    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SellingRoutes"/> class.</summary>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="logger">Logger.</param>
    public SellingRoutes(PanelStore store, ILogger logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>The packs, inactive ones included.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The packs.</returns>
    public async Task<PluginReply> PacksAsync(PluginCall call, CancellationToken ct)
    {
        if (call.Host is not IPluginHostSalesApi sales)
        {
            return Unsupported(call);
        }

        var offers = await sales.ListOffersAsync(ct);
        var waiting = await _store.WaitingPacksAsync(ct);
        return RouteContext.Ok(new PackRowsView(offers
            .Select(offer => new PackRowView(
                offer.Key,
                offer.Name,
                CreditPack.Credits(offer.Metadata) is { } credits ? CreditNumbers.Whole(credits, call.Language) : string.Empty,
                new MoneyView(offer.Price, offer.Currency),
                Texts.Get(
                    offer.Active ? TextKeys.PackOnSale : waiting.Contains(offer.Key) ? TextKeys.PackWaiting : TextKeys.PackHidden,
                    call.Language)))
            .ToList()));
    }

    /// <summary>Creates a pack or changes the one with the key.</summary>
    /// <param name="call">The admin call; its body is <c>{ key, name, credits, price, hidden }</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or why nothing was saved.</returns>
    public async Task<PluginReply> SavePackAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            if (call.Host is not IPluginHostSalesApi sales)
            {
                return Unsupported(call);
            }

            var body = RouteContext.BodyOf(call);
            var key = Text(body, "key");
            var name = Text(body, "name");
            if (key.Length is 0 or > IPluginHostSalesApi.MaxKeyLength || !KeyPattern().IsMatch(key)
                || name.Length is 0 or > IPluginHostSalesApi.MaxNameLength
                || Number(body, "credits") is not { } credits || credits != Math.Floor(credits) || credits is < 1 or > CreditPack.MaxCredits
                || Number(body, "price") is not { } price || price <= 0m || price > IPluginHostSalesApi.MaxPrice)
            {
                return RouteContext.Problem(call.Language, HttpStatusCode.BadRequest, TextKeys.PackBad);
            }

            var active = !(body is { } json && json.TryGetProperty("hidden", out var hidden) && hidden.ValueKind == JsonValueKind.True);
            var waiting = await _store.WaitingPacksAsync(ct);
            if (active && (await sales.ListOffersAsync(ct))
                .Count(offer => offer.Key != key && (offer.Active || waiting.Contains(offer.Key))) >= CreditsView.MaxPacks)
            {
                return RouteContext.Problem(call.Language, HttpStatusCode.Conflict, TextKeys.PackTooMany, CreditsView.MaxPacks);
            }

            // A pack paid while not connected could not be delivered, so it waits off sale for the connection.
            var later = active && await _store.ConnectionAsync(ct) is null;
            try
            {
                await sales.SaveOfferAsync(
                    new PluginOfferSpec(key, name, null, price, active && !later, CreditPack.Metadata((int)credits)), ct);
            }
            catch (PluginHostAccessException ex)
            {
                _logger.LogWarning("A credit pack was refused by the host: {Failure}", ex.Failure);
                return RouteContext.Problem(call.Language, HttpStatusCode.Conflict, TextKeys.PackRefused);
            }

            if (later || waiting.Contains(key))
            {
                var others = waiting.Where(other => other != key);
                await _store.SaveWaitingPacksAsync([.. later ? others.Append(key) : others], ct);
            }

            return RouteContext.Ok(new MessageView(Texts.Get(later ? TextKeys.PackSavedWaiting : TextKeys.PackSaved, call.Language)));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>Stops selling a pack; invoices keep it.</summary>
    /// <param name="call">The admin call; its body is <c>{ key }</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or why nothing was removed.</returns>
    public async Task<PluginReply> RemovePackAsync(PluginCall call, CancellationToken ct)
    {
        await ConnectionGate.Changes.WaitAsync(ct);
        try
        {
            if (call.Host is not IPluginHostSalesApi sales)
            {
                return Unsupported(call);
            }

            var key = Text(RouteContext.BodyOf(call), "key");
            try
            {
                await sales.RemoveOfferAsync(key, ct);
            }
            catch (PluginHostAccessException ex)
            {
                _logger.LogWarning("A credit pack could not be removed: {Failure}", ex.Failure);
                return RouteContext.Problem(call.Language, HttpStatusCode.NotFound, TextKeys.PackUnknown);
            }

            var waiting = await _store.WaitingPacksAsync(ct);
            if (waiting.Contains(key))
            {
                await _store.SaveWaitingPacksAsync([.. waiting.Where(other => other != key)], ct);
            }

            return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.PackRemoved, call.Language)));
        }
        finally
        {
            ConnectionGate.Changes.Release();
        }
    }

    /// <summary>The welcome gift and the threshold.</summary>
    /// <param name="call">The admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The settings.</returns>
    public async Task<PluginReply> ReadAsync(PluginCall call, CancellationToken ct)
    {
        var settings = await _store.SellingAsync(ct);
        return RouteContext.Ok(new SellingView(
            CreditNumbers.Whole(settings.WelcomeCredits, call.Language),
            CreditNumbers.Whole(settings.LowBalance, call.Language)));
    }

    /// <summary>Saves the welcome gift and the threshold; a field left empty keeps its value.</summary>
    /// <param name="call">The admin call; its body is <c>{ welcomeCredits, lowBalance }</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sentence, or why nothing was saved.</returns>
    public async Task<PluginReply> SaveAsync(PluginCall call, CancellationToken ct)
    {
        var body = RouteContext.BodyOf(call);
        var settings = await _store.SellingAsync(ct);
        if (!TryCount(body, "welcomeCredits", settings.WelcomeCredits, out var welcome)
            || !TryCount(body, "lowBalance", settings.LowBalance, out var low))
        {
            return RouteContext.Problem(call.Language, HttpStatusCode.BadRequest, TextKeys.SellingBad, CreditPack.MaxCredits);
        }

        await _store.SaveSellingAsync(settings with { WelcomeCredits = welcome, LowBalance = low }, ct);
        return RouteContext.Ok(new MessageView(Texts.Get(TextKeys.SellingSaved, call.Language)));
    }

    /// <summary>The pattern of an offer key, the host's rule.</summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("^[a-z0-9]+([-_.][a-z0-9]+)*$")]
    private static partial Regex KeyPattern();

    /// <summary>The reply on a host that cannot sell.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The problem.</returns>
    private static PluginReply Unsupported(PluginCall call) =>
        RouteContext.Problem(call.Language, HttpStatusCode.Conflict, TextKeys.PackUnsupported);

    /// <summary>A trimmed text member of a body, empty when there is none.</summary>
    /// <param name="body">The body.</param>
    /// <param name="name">The member.</param>
    /// <returns>The text.</returns>
    private static string Text(JsonElement? body, string name) =>
        body is { } json && json.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()!.Trim()
            : string.Empty;

    /// <summary>A number member of a body, sent as a number or as its digits.</summary>
    /// <param name="body">The body.</param>
    /// <param name="name">The member.</param>
    /// <returns>The number, or null.</returns>
    private static decimal? Number(JsonElement? body, string name)
    {
        if (body is not { } json || !json.TryGetProperty(name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.Number when member.TryGetDecimal(out var number) => number,
            JsonValueKind.String when decimal.TryParse(member.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) => number,
            _ => null,
        };
    }

    /// <summary>A whole count of 0 to <see cref="CreditPack.MaxCredits"/>, or the current value for an empty field.</summary>
    /// <param name="body">The body.</param>
    /// <param name="name">The member.</param>
    /// <param name="current">The value an empty field keeps.</param>
    /// <param name="count">The count.</param>
    /// <returns>False for a value that is not such a count.</returns>
    private static bool TryCount(JsonElement? body, string name, int current, out int count)
    {
        count = current;
        if (body is not { } json)
        {
            return false;
        }

        if (!json.TryGetProperty(name, out var member) || (member.ValueKind == JsonValueKind.String && member.GetString()!.Length == 0))
        {
            return true;
        }

        if (Number(body, name) is not { } number || number != Math.Floor(number) || number is < 0 or > CreditPack.MaxCredits)
        {
            return false;
        }

        count = (int)number;
        return true;
    }
}
