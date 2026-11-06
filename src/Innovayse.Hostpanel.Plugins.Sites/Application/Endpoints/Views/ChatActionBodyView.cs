namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>What a result card's action sends: the version the card names, so the route refuses it once the preview has moved.</summary>
/// <param name="ExpectedVersion">The version the card is about.</param>
internal sealed record ChatActionBodyView(int ExpectedVersion);
