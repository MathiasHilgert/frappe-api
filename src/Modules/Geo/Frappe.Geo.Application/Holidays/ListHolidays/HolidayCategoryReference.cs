namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>The category of a holiday.</summary>
/// <param name="Code">Its code.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record HolidayCategoryReference(string Code, string Name);
