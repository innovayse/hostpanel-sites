namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>What the owner can call one client by.</summary>
/// <param name="Name">The client's display name, or null while unknown.</param>
/// <param name="Number">The host's client number, or null while unknown.</param>
internal sealed record ClientEntry(string? Name, int? Number);
