namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>A numbered page with the total, for back-office tables that jump between pages.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Items">The items of this page.</param>
/// <param name="Page">The number of this page, starting at 1.</param>
/// <param name="PageSize">How many items a page holds.</param>
/// <param name="Total">How many items the whole list holds.</param>
public sealed record OffsetPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, long Total);
