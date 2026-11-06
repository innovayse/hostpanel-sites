namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One row of the steps a chat reply shows; a repeat of the id updates the row.</summary>
/// <param name="Id">The step's key.</param>
/// <param name="Label">The sentence, in the reader's language.</param>
/// <param name="State">One of the step states of <c>PluginChatEvents</c>.</param>
internal sealed record ChatStepView(string Id, string Label, string State);
