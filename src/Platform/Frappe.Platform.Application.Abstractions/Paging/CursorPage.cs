namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>Builds pages from what a query service fetched.</summary>
public static class CursorPage
{
    /// <summary>
    /// The page of a request, from <see cref="PageRequest.Fetch"/> items read in order: the extra item, when it
    /// is there, is dropped and makes the id of the last kept item the next cursor.
    /// </summary>
    public static CursorPage<T> From<T>(IReadOnlyList<T> fetched, PageRequest request, Func<T, Guid> id)
    {
        ArgumentNullException.ThrowIfNull(fetched);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(id);
        if (fetched.Count <= request.Limit)
            return new CursorPage<T>(fetched, NextCursor: null);

        T[] items = [.. fetched.Take(request.Limit)];
        return new CursorPage<T>(items, Cursor.Encode(id(items[^1])));
    }
}
