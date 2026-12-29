using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>A moment on one day of work, as the hours of that day leave it.</summary>
internal sealed record MomentOfADay(MomentCode Code, DateTimeOffset From, DateTimeOffset To);
