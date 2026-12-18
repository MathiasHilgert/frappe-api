namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>
/// The place a calendar of holidays belongs to: enough to show it without asking for it.
/// </summary>
/// <param name="Code">The code of the country, or of the division.</param>
/// <param name="Name">The name of the country in the language of the request, or the official name of the division.</param>
/// <param name="Kind"><c>country</c>, or the level of the division, one of those its country names.</param>
internal sealed record HolidayPlace(string Code, string Name, string Kind)
{
    /// <summary>The kind of the one place that is no division.</summary>
    public const string Country = "country";
}
