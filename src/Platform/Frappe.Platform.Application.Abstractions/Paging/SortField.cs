using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>One field a list is sorted by, already checked against the fields the endpoint allows.</summary>
public sealed record SortField
{
    private SortField(string name, bool descending)
    {
        Name = name;
        Descending = descending;
    }

    public string Name { get; }

    public bool Descending { get; }

    /// <summary>
    /// Reads the <c>sort</c> query parameter: comma-separated field names, <c>-</c> in front for descending. Only
    /// the fields the endpoint lists are accepted; without the parameter the first of them is the order.
    /// </summary>
    public static Result<IReadOnlyList<SortField>> Parse(string? sort, IReadOnlyList<string> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);
        if (string.IsNullOrWhiteSpace(sort))
            return Result.Of<IReadOnlyList<SortField>>([new SortField(allowed[0], descending: false)]);

        List<SortField> fields = [];
        List<FieldError> errors = [];
        foreach (var part in sort.Split(',', StringSplitOptions.TrimEntries))
        {
            var descending = part.StartsWith('-', StringComparison.Ordinal);
            var name = descending ? part[1..] : part;
            if (allowed.Contains(name, StringComparer.Ordinal))
            {
                fields.Add(new SortField(name, descending));
            }
            else
            {
                errors.Add(
                    new FieldError(
                        "sort",
                        PagingErrors.UnknownSortFieldCode,
                        $"'{name}' is not a field this list sorts by. Allowed: {string.Join(", ", allowed)}."
                    )
                );
            }
        }

        return errors.Count == 0 ? Result.Of<IReadOnlyList<SortField>>(fields) : Error.Validation(errors);
    }

    /// <summary>
    /// Reads the <c>sort</c> query parameter of a list that sorts by one field at a time. A second field is
    /// refused: taking the first in silence would answer in an order the client did not ask for.
    /// </summary>
    public static Result<SortField> ParseOne(string? sort, IReadOnlyList<string> allowed)
    {
        var fields = Parse(sort, allowed);
        if (fields.IsFailure)
            return fields.Error;

        if (fields.Value.Count == 1)
            return fields.Value[0];

        return Error.Validation([
            new FieldError("sort", PagingErrors.SeveralSortFieldsCode, "This list sorts by one field at a time."),
        ]);
    }
}
