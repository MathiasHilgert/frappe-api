using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

/// <summary>Keeps what is open on a date in one column.</summary>
[JsonColumn]
internal sealed class DayPlanConverter()
    : ValueConverter<DayPlan, string>(plan => StoredHours.WritePlan(plan), written => StoredHours.ReadPlan(written));
