namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A page of items.</summary>
/// <typeparam name="T">The item.</typeparam>
/// <param name="Items">The items.</param>
/// <param name="PageNumber">1-based page.</param>
/// <param name="PageSize">Page size.</param>
/// <param name="TotalCount">All items.</param>
internal sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);
