using Hostpanel.Sdk.Plugins.Ui;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>
/// The names of the events the plugin writes into a turn's stream, all read by the host's chat block. None of them is
/// a name the host keeps for itself (<see cref="HostStreamEventNames"/>): the host refuses such an event and ends the
/// turn with its own "could not complete the request" error. The end of a turn is the end of the stream, which the
/// chat block treats as done; a refusal is a sentence written into the reply (<see cref="Message"/>) and a failure
/// during a turn an <c>issue</c>, because the chat block's <c>error</c> event is the host's.
/// </summary>
internal static class ChatEventNames
{
    /// <summary>A piece of the AI's answer text, appended to the reply.</summary>
    public const string Delta = "delta";

    /// <summary>A whole reply that replaces what the reply shows; used for a refusal or failure sentence when nothing was written yet.</summary>
    public const string Message = "message";

    /// <summary>A progress line, such as the step the AI is on or the credits left; cleared when the turn ends.</summary>
    public const string Status = "status";

    /// <summary>
    /// Sent while the AI is busy in silence, such as building a version: the host ends a stream that stays silent past its
    /// call limit, and the chat block ignores an event it does not know.
    /// </summary>
    public const string KeepAlive = "keepalive";

    /// <summary>Every name the plugin sends, for the test that keeps them apart from the host's reserved names.</summary>
    public static readonly IReadOnlyList<string> All = [Delta, Message, Status, KeepAlive, PluginChatEvents.Step, PluginChatEvents.Result, PluginChatEvents.Issue];
}
