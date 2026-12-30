namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A price as the panel's money format reads it.</summary>
/// <param name="Amount">The amount.</param>
/// <param name="Currency">The ISO 4217 code.</param>
internal sealed record MoneyView(decimal Amount, string Currency);
