namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>One product of the admin overview's table. The host gives a plugin product ids only, never product names.</summary>
/// <param name="Product">The product, as its id ("#36").</param>
/// <param name="Purpose">What the plugin uses it for, in the admin's language.</param>
/// <param name="StartCredits">The one-time credits a buyer gets, or the word for none.</param>
internal sealed record AdminProductView(string Product, string Purpose, string StartCredits);
