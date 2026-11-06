namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>When a card's action has finished: the work it starts runs on after its reply, so the page keeps reading until this holds.</summary>
/// <param name="Route">The route read.</param>
/// <param name="Field">The field of its reply.</param>
/// <param name="EqualsAny">The values that mean the work ended; which the chat block reads as the condition's <c>equals</c>; a record cannot have a member named so.</param>
internal sealed record ChatUntilView(ChatRouteView Route, string Field, IReadOnlyList<string> EqualsAny);
