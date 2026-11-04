namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>An owner's credits.</summary>
/// <param name="Balance">What the open purchases have left.</param>
/// <param name="Held">What running turns reserve.</param>
/// <param name="Available">What a new turn may still reserve.</param>
/// <param name="Paused">Whether turns are paused because a renewal lapsed.</param>
internal sealed record CreditsInfo(decimal Balance, decimal Held, decimal Available, bool Paused);
