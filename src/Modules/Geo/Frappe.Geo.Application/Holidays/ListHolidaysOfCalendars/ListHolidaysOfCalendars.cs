using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidaysOfCalendars;

/// <summary>Another module knows whose calendars it follows, and asks what is still kept.</summary>
[System]
internal sealed record ListHolidaysOfCalendars(IReadOnlyList<string> Places, HolidaySpan Span)
    : IQuery<Result<HolidaysOfCalendars>>;
