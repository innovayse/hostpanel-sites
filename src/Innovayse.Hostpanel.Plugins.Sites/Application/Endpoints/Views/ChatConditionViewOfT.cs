namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>
/// A condition a result card's action hands the chat block, in the shape of a view document's condition: the route is
/// read, one field of its reply is taken, and the condition holds when that field equals one of the values. The chat
/// block reads it for two questions, when an action is still on offer and when the work it started has ended.
/// </summary>
/// <typeparam name="TValue">What the field is compared with: a status word, or a version number.</typeparam>
/// <param name="Route">The route read.</param>
/// <param name="Field">The field of its reply.</param>
/// <param name="EqualsAny">The values one of which the field must equal; the chat block reads this as the condition's <c>equals</c>, which a record cannot have as a member name.</param>
internal sealed record ChatConditionView<TValue>(ChatRouteView Route, string Field, IReadOnlyList<TValue> EqualsAny);
