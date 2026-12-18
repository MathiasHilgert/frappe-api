using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

/// <summary>
/// Brings the national calendars of every country with a holidays file, for this year and the next two, to what their
/// sources say. Run by the holiday job, in no tenant: holidays are the same for every business.
/// </summary>
/// <param name="At">The tick that asked.</param>
[System]
internal sealed record RefreshHolidays(DateTimeOffset At) : ICommand<Result>;
