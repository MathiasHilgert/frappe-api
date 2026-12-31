using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays;

/// <summary>The days a question about holidays is of.</summary>
internal sealed record HolidaySpan
{
    /// <summary>The longest one: a leap year.</summary>
    public const int Longest = 366;

    public const string InvalidCode = "geo.holidays.span_invalid";
    public const string TooManyPlacesCode = "geo.holidays.too_many_places";

    public static readonly Error TooManyPlaces = Error.Validation(
        TooManyPlacesCode,
        $"The holidays of up to {IGeoFacade.MaxPlacesOfHolidays} places are asked at once."
    );

    private static readonly Error Invalid = Error.Validation(
        InvalidCode,
        $"to must be on or after from, and the two may span at most {Longest} days."
    );

    private HolidaySpan(DateOnly first, DateOnly last) => (First, Last) = (first, last);

    public DateOnly First { get; }

    public DateOnly Last { get; }

    public static Result<HolidaySpan> Create(DateOnly first, DateOnly last) =>
        last < first || last.DayNumber - first.DayNumber >= Longest ? Invalid : new HolidaySpan(first, last);
}
