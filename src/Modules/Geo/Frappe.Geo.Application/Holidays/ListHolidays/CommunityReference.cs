namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>The community a holiday applies to.</summary>
/// <param name="Code">Its code.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record CommunityReference(string Code, string Name);
