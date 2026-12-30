namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The owner's credit packs.</summary>
/// <param name="Items">The rows.</param>
internal sealed record PackRowsView(IReadOnlyList<PackRowView> Items);
