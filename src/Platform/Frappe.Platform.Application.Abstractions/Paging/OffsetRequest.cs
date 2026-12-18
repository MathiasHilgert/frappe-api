using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>One numbered page of a list.</summary>
public sealed record OffsetRequest
{
    private OffsetRequest(int page, int pageSize)
    {
        Page = page;
        PageSize = pageSize;
    }

    /// <summary>The number of the page, starting at 1.</summary>
    public int Page { get; }

    /// <summary>How many items a page holds, between 1 and <see cref="PageLimits.Max"/>.</summary>
    public int PageSize { get; }

    /// <summary>How many items the pages before this one hold.</summary>
    public int Skip => (Page - 1) * PageSize;

    /// <summary>Reads the <c>page</c> and <c>pageSize</c> query parameters of a list endpoint that enabled them.</summary>
    public static Result<OffsetRequest> Create(int? page, int? pageSize)
    {
        List<FieldError> errors = [];
        var number = page ?? 1;
        var size = pageSize ?? PageLimits.Default;
        if (number < 1)
            errors.Add(new FieldError("page", PagingErrors.PageOutOfRangeCode, "page starts at 1."));

        if (size is < 1 or > PageLimits.Max)
        {
            errors.Add(
                new FieldError(
                    "pageSize",
                    PagingErrors.LimitOutOfRangeCode,
                    $"pageSize must be between 1 and {PageLimits.Max}."
                )
            );
        }

        if (errors.Count == 0 && number - 1 > int.MaxValue / size)
            errors.Add(new FieldError("page", PagingErrors.PageOutOfRangeCode, "page is too high."));

        return errors.Count == 0 ? new OffsetRequest(number, size) : Error.Validation(errors);
    }
}
