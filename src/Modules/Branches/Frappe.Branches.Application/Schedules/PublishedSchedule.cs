using Frappe.Branches.Application.Branches;
using Frappe.Branches.Contracts.Data;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Turns the time of a branch into the plain values that leave the module.</summary>
internal static class PublishedSchedule
{
    public static ScheduleData Of(ScheduleFacts schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return new(
            [.. schedule.Rules.Select(rule => new DayRuleData(rule.From, rule.Zone.Value, rule.EndsAt))],
            schedule.Hours is null ? null : Of(schedule.Hours)
        );
    }

    private static HoursData Of(Hours hours) =>
        new(
            Of(hours.Week),
            hours.LastOrder.Value,
            [
                .. hours
                    .Services.OrderBy(own => own.Key)
                    .Select(own => new ServiceHoursData(
                        PublishedBranch.CodeOf(own.Key),
                        own.Value.Week is null ? null : Of(own.Value.Week),
                        own.Value.LastOrder?.Value
                    )),
            ]
        );

    private static IReadOnlyList<DayData> Of(Week week) =>
        [
            .. Week.Days.Select(day => new DayData(
                CodeOf(day),
                week[day].IsAllDay,
                [.. week[day].Shifts.Select(shift => new ShiftData(shift.From, shift.To))]
            )),
        ];

    private static string CodeOf(DayOfWeek day) =>
        day switch
        {
            DayOfWeek.Monday => "monday",
            DayOfWeek.Tuesday => "tuesday",
            DayOfWeek.Wednesday => "wednesday",
            DayOfWeek.Thursday => "thursday",
            DayOfWeek.Friday => "friday",
            DayOfWeek.Saturday => "saturday",
            DayOfWeek.Sunday => "sunday",
            _ => throw new ArgumentOutOfRangeException(nameof(day), day, "It has no code."),
        };
}
