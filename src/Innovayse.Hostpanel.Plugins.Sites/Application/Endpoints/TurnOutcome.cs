using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>What a turn really did, read from the site after it.</summary>
/// <param name="Card">The result card, or null when the turn made no version.</param>
/// <param name="CorrectedStep">The step row the real state overrules, or null.</param>
internal sealed record TurnOutcome(ChatResultView? Card, ChatStepView? CorrectedStep);
