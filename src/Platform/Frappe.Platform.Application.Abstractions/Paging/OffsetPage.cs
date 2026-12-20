namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>Builds numbered pages from what a query service read.</summary>
public static class OffsetPage
{
    /// <summary>The page of a request. One past the end has no items and still says the total.</summary>
    /// <param name="items">The items of this page, at most <see cref="OffsetRequest.PageSize"/>.</param>
    /// <param name="request">The page that was asked for.</param>
    /// <param name="total">How many items match the same filters, on every page.</param>
    public static OffsetPage<T> From<T>(IReadOnlyList<T> items, OffsetRequest request, long total)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(request);
        return new OffsetPage<T>(items, request.Page, request.PageSize, total);
    }
}
