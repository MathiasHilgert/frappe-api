namespace Frappe.Platform.Application.Abstractions.Paging;

public static class PagingErrors
{
    public const string LimitOutOfRangeCode = "platform.request.limit_out_of_range";

    public const string PageOutOfRangeCode = "platform.request.page_out_of_range";

    public const string InvalidCursorCode = "platform.request.invalid_cursor";

    public const string UnknownSortFieldCode = "platform.request.unknown_sort_field";
}
