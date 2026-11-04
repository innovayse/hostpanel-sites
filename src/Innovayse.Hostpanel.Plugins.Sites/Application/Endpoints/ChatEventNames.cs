namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The names of the events the chat block reads from a turn's stream.</summary>
internal static class ChatEventNames
{
    /// <summary>A piece of the AI's answer text.</summary>
    public const string Delta = "delta";

    /// <summary>A progress line, such as the step the AI is on or the credits left.</summary>
    public const string Status = "status";

    /// <summary>A refusal or failure sentence; the turn ends after it.</summary>
    public const string Error = "error";

    /// <summary>The turn has ended.</summary>
    public const string Done = "done";

    /// <summary>A link the turn offers, such as the stage preview.</summary>
    public const string Link = "link";
}
