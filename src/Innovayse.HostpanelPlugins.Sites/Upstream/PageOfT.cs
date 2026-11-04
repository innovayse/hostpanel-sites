namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A page of items, in the paginated list shape innovayse-sites answers with.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <param name="Items">The items of this page; empty when there are none.</param>
/// <param name="PageNumber">The 1-based page number.</param>
/// <param name="PageSize">The most items a page holds.</param>
/// <param name="TotalCount">The number of items across every page.</param>
internal sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);
