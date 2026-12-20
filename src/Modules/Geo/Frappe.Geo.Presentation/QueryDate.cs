using System.Globalization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Presentation;

/// <summary>A day a caller wrote in a query string, as <c>yyyy-MM-dd</c>.</summary>
internal static class QueryDate
{
    public const string InvalidCode = "geo.query.date_invalid";

    public static Result<DateOnly> Of(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : Error.Validation(InvalidCode, "The day must be written yyyy-MM-dd.");
}
