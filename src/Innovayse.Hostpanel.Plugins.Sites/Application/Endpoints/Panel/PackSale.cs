using Hostpanel.Sdk.Plugins.Host;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// Keeps packs off sale while the panel is not connected, because a paid pack could not be delivered then. The packs taken
/// off are remembered and put back once connected. Both directions are safe to repeat, and a host call that fails leaves
/// its pack for the next time.
/// </summary>
internal sealed class PackSale
{
    /// <summary>The plugin-wide records.</summary>
    private readonly PanelStore _store;

    /// <summary>Logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PackSale"/> class.</summary>
    /// <param name="store">The plugin-wide records.</param>
    /// <param name="logger">Logger.</param>
    public PackSale(PanelStore store, ILogger logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>Takes every pack off sale and remembers it.</summary>
    /// <param name="host">The host API of an admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>False when a pack may still be on sale.</returns>
    public async Task<bool> TakeOffAsync(IPluginHostApi host, CancellationToken ct)
    {
        if (host is not IPluginHostSalesApi sales || await ListAsync(sales, ct) is not { } offers)
        {
            return host is not IPluginHostSalesApi;
        }

        var onSale = offers.Where(offer => offer.Active).ToList();
        if (onSale.Count == 0)
        {
            return true;
        }

        // Remembered before the first change, so a call cut off half way still knows what to put back.
        await _store.SaveWaitingPacksAsync([.. (await _store.WaitingPacksAsync(ct)).Union(onSale.Select(offer => offer.Key))], ct);
        var all = true;
        foreach (var offer in onSale)
        {
            all &= await SaveAsync(sales, offer, false, ct);
        }

        return all;
    }

    /// <summary>Puts the remembered packs back on sale; a pack removed meanwhile is forgotten.</summary>
    /// <param name="host">The host API of an admin call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task PutBackAsync(IPluginHostApi host, CancellationToken ct)
    {
        var waiting = await _store.WaitingPacksAsync(ct);
        if (waiting.Count == 0 || host is not IPluginHostSalesApi sales || await ListAsync(sales, ct) is not { } offers)
        {
            return;
        }

        var left = new List<string>();
        foreach (var offer in offers.Where(offer => !offer.Active && waiting.Contains(offer.Key)))
        {
            if (!await SaveAsync(sales, offer, true, ct))
            {
                left.Add(offer.Key);
            }
        }

        await _store.SaveWaitingPacksAsync(left, ct);
    }

    /// <summary>The plugin's offers.</summary>
    /// <param name="sales">The host's sales API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The offers, or null when the host would not list them.</returns>
    private async Task<IReadOnlyList<PluginOffer>?> ListAsync(IPluginHostSalesApi sales, CancellationToken ct)
    {
        try
        {
            return await sales.ListOffersAsync(ct);
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("The packs could not be listed: {Failure}", ex.Failure);
            return null;
        }
    }

    /// <summary>Saves an offer as it is, on or off sale.</summary>
    /// <param name="sales">The host's sales API.</param>
    /// <param name="offer">The offer.</param>
    /// <param name="active">Whether it is on sale.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>False when the host refused.</returns>
    private async Task<bool> SaveAsync(IPluginHostSalesApi sales, PluginOffer offer, bool active, CancellationToken ct)
    {
        try
        {
            await sales.SaveOfferAsync(
                new PluginOfferSpec(offer.Key, offer.Name, offer.Description, offer.Price, active, offer.Metadata), ct);
            return true;
        }
        catch (PluginHostAccessException ex)
        {
            _logger.LogWarning("A credit pack could not be changed: {Failure}", ex.Failure);
            return false;
        }
    }
}
