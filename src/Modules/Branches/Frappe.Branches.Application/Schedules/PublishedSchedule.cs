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
            schedule.Hours is null ? null : Of(schedule.Hours),
            schedule.Next is { } next ? new(next.From, Of(next.Hours)) : null,
            [.. schedule.Periods.Select(Of)],
            [.. schedule.Stops.Select(Of)],
            [.. schedule.Dates.Select(Of)],
            [.. schedule.InForce.Select(Of)]
        );
    }

    private static PeriodData Of(Period period) =>
        new(period.FirstDay, period.LastDay, period.Hours is null ? null : Of(period.Hours));

    private static StopData Of(Stop stop) =>
        new(
            stop.Id.Value,
            stop.Weekday is { } weekday ? CodeOf(weekday) : null,
            stop.FirstDay,
            stop.LastDay,
            stop.Cancelled,
            new(stop.From, stop.To),
            stop.Locality.Value,
            stop.IsPublic
        );

    private static SpecialDateData Of(SpecialDate date) =>
        new(
            date.Day,
            date.Plan.Branch.IsAllDay,
            Of(date.Plan.Branch.Shifts),
            [
                .. date
                    .Plan.Services.OrderBy(own => own.Key)
                    .Select(own => new ServiceDateData(
                        PublishedBranch.CodeOf(own.Key),
                        own.Value.IsAllDay,
                        Of(own.Value.Shifts)
                    )),
            ]
        );

    private static LiveData Of(LiveChange change) =>
        new(
            change.Id.Value,
            change.Service is { } service ? PublishedBranch.CodeOf(service) : null,
            change.IsOpen,
            change.From,
            change.Until
        );

    private static IReadOnlyList<ShiftData> Of(IEnumerable<Shift> shifts) =>
        [.. shifts.Select(shift => new ShiftData(shift.From, shift.To))];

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
            ],
            [
                .. hours.Moments.Select(moment => new MomentData(
                    moment.Code.Value,
                    [.. moment.Days.Select(CodeOf)],
                    new(moment.Shift.From, moment.Shift.To)
                )),
            ]
        );

    private static IReadOnlyList<DayData> Of(Week week) =>
        [.. Week.Days.Select(day => new DayData(CodeOf(day), week[day].IsAllDay, Of(week[day].Shifts)))];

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
