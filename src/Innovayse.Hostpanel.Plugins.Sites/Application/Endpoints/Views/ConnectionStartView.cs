namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The answer to starting a connection: the approval page the button opens and the code to compare there.</summary>
/// <param name="Url">The approval page.</param>
/// <param name="Message">The sentence shown under the button.</param>
internal sealed record ConnectionStartView(string Url, string Message);
