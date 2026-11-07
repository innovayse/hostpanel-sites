using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A button on a result card: it calls a route, or sends the conversation's last message again.</summary>
/// <param name="Label">The button's text.</param>
/// <param name="Route">The route it calls, or null; left out so the chat block sees exactly one kind of action.</param>
/// <param name="Confirm">The question asked first, or null.</param>
/// <param name="Resend">True when it sends the last message again; left out otherwise.</param>
/// <param name="Until">When the work it starts has ended, as the state's words for it, or null; left out then.</param>
/// <param name="Body">What the call sends, or null; left out then.</param>
/// <param name="VisibleWhen">While the button is still on offer, as the version of the state it is about, or null for always; left out then.</param>
internal sealed record ChatResultActionView(
    string Label,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatRouteView? Route,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Confirm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Resend,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatConditionView<string>? Until = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatActionBodyView? Body = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatConditionView<int>? VisibleWhen = null);
