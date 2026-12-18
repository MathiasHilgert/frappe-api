namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

/// <summary>What refreshing one calendar found besides its holidays.</summary>
/// <param name="SourceSilentSince">
/// Since when the official source has not answered, once that is longer than a calendar may go unchecked.
/// </param>
internal sealed record RefreshedCalendar(DateTimeOffset? SourceSilentSince);
