using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>A client's AI credits: the balance and the owner's packs. The client is the one the host names for the call.</summary>
internal sealed class CreditRoutes
{
    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>Reads the client's credits.</summary>
    private readonly ClientCredits _credits;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CreditRoutes"/> class.</summary>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="credits">Reads the client's credits.</param>
    /// <param name="logger">Logger.</param>
    public CreditRoutes(PanelStore store, ClientCredits credits, ILogger logger)
    {
        _store = store;
        _credits = credits;
        _logger = logger;
    }

    /// <summary>The client's credits and the packs they can buy; a client with a service seen for the first time gets the welcome gift.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits.</returns>
    public async Task<PluginReply> ReadAsync(PluginCall call, CancellationToken ct)
    {
        // The gift is for a client who has a service to build a site on, not for every registered one.
        var services = await call.Host.ListServicesAsync(ct);
        var balance = await BalanceAsync(call, services.Count > 0, ct);
        var packs = balance is null ? [] : await PacksAsync(call, ct);
        BuyablePackView Place(int index) => index < packs.Count ? packs[index] : BuyablePackView.Empty;
        return RouteContext.Ok(new CreditsView(
            Available: balance is not null,
            Unavailable: balance is null,
            Empty: balance == 0m,
            Balance: balance is { } left ? CreditNumbers.Whole(left, call.Language) : string.Empty,
            Pack1: Place(0),
            Pack2: Place(1),
            Pack3: Place(2),
            Pack4: Place(3),
            Pack5: Place(4),
            Pack6: Place(5)));
    }

    /// <summary>The client's whole credits left, or null when the panel is not connected or the AI service could not say.</summary>
    /// <param name="call">A client area call.</param>
    /// <param name="welcome">Whether a client seen for the first time gets the welcome gift now.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The credits.</returns>
    /// <exception cref="InvalidOperationException">The call names no client, which the host's contract forbids.</exception>
    public async Task<decimal?> BalanceAsync(PluginCall call, bool welcome, CancellationToken ct)
    {
        var clientRef = call.Caller.ClientRef
            ?? throw new InvalidOperationException("The host sent a client area call without a client, which its contract forbids.");
        if (await _store.ConnectionAsync(ct) is not { } connection)
        {
            await call.Store.RemoveAsync(ClientCredits.OldKeyRecord, ct);
            return null;
        }

        var owner = OwnerRef.FromClientRef(connection.OwnerPrefix, clientRef);
        if (welcome)
        {
            await _credits.PrepareAsync(call, connection, owner, ct);
        }

        return await _credits.RemainingAsync(connection, owner, ct);
    }

    /// <summary>The owner's packs the caller can buy; none when the host cannot sell or the caller may not order.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>At most <see cref="CreditsView.MaxPacks"/> packs, cheapest first.</returns>
    private async Task<IReadOnlyList<BuyablePackView>> PacksAsync(PluginCall call, CancellationToken ct)
    {
        if (call.Host is not IPluginHostSalesApi sales)
        {
            return [];
        }

        IReadOnlyList<PluginOffer> offers;
        try
        {
            offers = await sales.ListOffersAsync(ct);
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("The packs could not be listed: {Failure}", ex.Failure);
            return [];
        }

        return offers
            .Where(offer => offer.Active)
            .Select(offer => (Offer: offer, Credits: CreditPack.Credits(offer.Metadata)))
            .Where(pack => pack.Credits is not null)
            .Take(CreditsView.MaxPacks)
            .Select(pack => new BuyablePackView(
                true,
                PackText.Of(call.Language, pack.Offer.Name, pack.Credits!.Value, pack.Offer.Price, pack.Offer.Currency),
                pack.Offer.CheckoutPath))
            .ToList();
    }
}
