using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>
/// One page of a list that is read from where the last one ended: by when its items were created, or by another order that
/// the item of the cursor has a place in.
/// </summary>
public sealed record PageRequest
{
    private PageRequest(int limit, Guid? after)
    {
        Limit = limit;
        After = after;
    }

    /// <summary>How many items the page holds at most, between 1 and <see cref="PageLimits.Max"/>.</summary>
    public int Limit { get; }

    /// <summary>The id of the last item of the previous page; <see langword="null"/> for the first page.</summary>
    public Guid? After { get; }

    /// <summary>One more than the page holds: the extra item says whether another page follows.</summary>
    public int Fetch => Limit + 1;

    /// <summary>Reads the <c>limit</c> and <c>cursor</c> query parameters of a list endpoint.</summary>
    public static Result<PageRequest> Create(int? limit, string? cursor)
    {
        List<FieldError> errors = [];
        var size = limit ?? PageLimits.Default;
        if (size is < 1 or > PageLimits.Max)
        {
            errors.Add(
                new FieldError(
                    "limit",
                    PagingErrors.LimitOutOfRangeCode,
                    $"limit must be between 1 and {PageLimits.Max}."
                )
            );
        }

        Guid? after = null;
        if (cursor is not null)
        {
            if (Cursor.TryDecode(cursor, out var id))
                after = id;
            else
                errors.Add(
                    new FieldError("cursor", PagingErrors.InvalidCursorCode, "cursor is not one this API returned.")
                );
        }

        return errors.Count == 0 ? new PageRequest(size, after) : Error.Validation(errors);
    }
}
