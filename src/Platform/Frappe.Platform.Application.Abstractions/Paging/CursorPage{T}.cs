namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>A page of a list and the cursor of the next one. Every list a module returns is a page.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Items">The items of this page.</param>
/// <param name="NextCursor">What to send as <c>cursor</c> for the next page; <see langword="null"/> on the last page.</param>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor);
