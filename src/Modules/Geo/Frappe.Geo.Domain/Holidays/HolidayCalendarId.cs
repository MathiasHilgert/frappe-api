using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>A calendar is one place and one year: <c>AR/2027</c> for the country, <c>AR-14/2027</c> for a division.</summary>
internal readonly record struct HolidayCalendarId(string Value) : IValueObject<string>
{
    public static HolidayCalendarId Of(CountryCode country, DivisionCode? division, int year) =>
        new($"{division?.Value ?? country.Value}/{year}");
}
