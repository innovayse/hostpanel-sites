namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The caller's AI credits.</summary>
/// <param name="Available">Whole credits available, never below zero.</param>
/// <param name="Paused">Whether the AI is paused.</param>
internal sealed record CreditsView(decimal Available, bool Paused);
