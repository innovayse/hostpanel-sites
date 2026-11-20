namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>An owner's credits, as the AI service answers them.</summary>
/// <param name="Balance">Credits the open purchases have left.</param>
/// <param name="Held">Credits running turns reserve.</param>
/// <param name="Available">Credits a new turn may still reserve.</param>
/// <param name="Paused">Whether turns are paused because a renewal lapsed.</param>
internal sealed record CreditsInfo(decimal Balance, decimal Held, decimal Available, bool Paused);
