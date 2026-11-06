namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The card closing a chat turn, written from the version's real state.</summary>
/// <param name="Tone">One of the tones of <c>PluginChatEvents</c>.</param>
/// <param name="Title">The heading.</param>
/// <param name="Text">The sentence below it.</param>
/// <param name="Actions">The buttons.</param>
/// <param name="Details">The lines behind the card's details switch; none for no switch.</param>
internal sealed record ChatResultView(string Tone, string Title, string Text, IReadOnlyList<ChatResultActionView> Actions, IReadOnlyList<string> Details);
