namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The selling settings as the admin overview shows them.</summary>
/// <param name="WelcomeCredits">The welcome gift, digits grouped for the reader.</param>
/// <param name="LowBalance">The warning threshold, digits grouped for the reader.</param>
internal sealed record SellingView(string WelcomeCredits, string LowBalance);
