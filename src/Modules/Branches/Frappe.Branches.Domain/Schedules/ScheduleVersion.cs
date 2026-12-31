using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>Which version of a schedule somebody read.</summary>
internal readonly record struct ScheduleVersion(long Value) : IValueObject<long>;
