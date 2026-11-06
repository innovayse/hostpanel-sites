using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A button on a result card: it calls a route, or sends the conversation's last message again.</summary>
/// <param name="Label">The button's text.</param>
/// <param name="Route">The route it calls, or null; left out so the chat block sees exactly one kind of action.</param>
/// <param name="Confirm">The question asked first, or null.</param>
/// <param name="Resend">True when it sends the last message again; left out otherwise.</param>
/// <param name="Until">When the work it starts has ended, or null; left out then.</param>
/// <param name="Body">What the call sends, or null; left out then.</param>
internal sealed record ChatResultActionView(
    string Label,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatRouteView? Route,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Confirm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Resend,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatUntilView? Until = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChatActionBodyView? Body = null);
