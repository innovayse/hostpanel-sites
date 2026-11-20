namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>Whether the AI still works on the chat's last message.</summary>
/// <param name="Running">True while the AI service runs a turn whose stream was cut off.</param>
internal sealed record ChatStatusView(bool Running);
