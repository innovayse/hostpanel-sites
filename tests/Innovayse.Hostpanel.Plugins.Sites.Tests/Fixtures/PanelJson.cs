namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>The answers of the panel routes of the AI service, as the tests script them.</summary>
public static class PanelJson
{
    /// <summary>One client's balance.</summary>
    /// <param name="ownerRef">The client's owner.</param>
    /// <param name="remaining">The credits left.</param>
    /// <returns>The JSON.</returns>
    public static string Client(string ownerRef, decimal remaining) => System.Text.Json.JsonSerializer.Serialize(
        new { ownerRef, granted = remaining, spent = 0, held = 0, remaining, lastUsedAt = (DateTimeOffset?)null });

    /// <summary>A grant.</summary>
    /// <param name="credits">The credits granted.</param>
    /// <param name="unspent">The credits not used.</param>
    /// <param name="refunded">The credits taken back.</param>
    /// <returns>The JSON.</returns>
    public static string Grant(decimal credits, decimal unspent, decimal refunded = 0) =>
        System.Text.Json.JsonSerializer.Serialize(new { credits, unspent, refunded });

    /// <summary>The owner's account.</summary>
    /// <param name="balance">The balance.</param>
    /// <param name="soldUnspent">The credits clients hold.</param>
    /// <returns>The JSON.</returns>
    public static string Account(decimal balance, decimal soldUnspent) => System.Text.Json.JsonSerializer.Serialize(new
    {
        organizationName = "Acme Hosting",
        ownerRefPrefix = "hp1",
        balance,
        soldUnspent,
        usedThisMonth = 7,
        addCreditsUrl = "https://sonik.innovayse.com/billing",
    });

    /// <summary>The answer to a refund.</summary>
    /// <param name="refunded">Everything taken back of the grant.</param>
    /// <returns>The JSON.</returns>
    public static string Refund(decimal refunded) =>
        System.Text.Json.JsonSerializer.Serialize(new { refunded, remaining = 0 });
}
