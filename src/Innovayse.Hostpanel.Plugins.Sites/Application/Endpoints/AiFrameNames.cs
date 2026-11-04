namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;

/// <summary>The names of the events innovayse-ai streams during a chat turn.</summary>
internal static class AiFrameNames
{
    /// <summary>The AI started a conversation; carries its id.</summary>
    public const string ConversationStarted = "conversation.started";

    /// <summary>A piece of the answer text.</summary>
    public const string MessageDelta = "message.delta";

    /// <summary>The AI calls a tool.</summary>
    public const string ToolCall = "tool.call";

    /// <summary>A tool's result.</summary>
    public const string ToolResult = "tool.result";

    /// <summary>What the turn cost and the credits left.</summary>
    public const string Usage = "usage";

    /// <summary>The turn failed; carries an error code.</summary>
    public const string Error = "error";

    /// <summary>The turn ended.</summary>
    public const string Done = "done";
}
