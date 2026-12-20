namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>What was said in a clip from the chat's microphone, for the message field.</summary>
/// <param name="Text">The text; empty when nothing was said.</param>
internal sealed record VoiceTextView(string Text);
