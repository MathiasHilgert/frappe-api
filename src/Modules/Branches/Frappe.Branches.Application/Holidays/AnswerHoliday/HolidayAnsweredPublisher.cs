using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Holidays.AnswerHoliday;

internal sealed class HolidayAnsweredPublisher : IPublisher<HolidayAnswered, HolidayAnsweredV1>
{
    public static HolidayAnsweredV1 Of(Holiday holiday, BranchId branch, HolidayAnswer answer) =>
        new(holiday.Calendar, holiday.Key, holiday.Day, branch.Value, CodeOf(answer));

    public HolidayAnsweredV1 Map(HolidayAnswered domainEvent) =>
        Of(domainEvent.Holiday, domainEvent.BranchId, domainEvent.Answer);

    private static string CodeOf(HolidayAnswer answer) =>
        answer switch
        {
            HolidayAnswer.AsUsual => "as_usual",
            HolidayAnswer.Closed => "closed",
            HolidayAnswer.OtherHours => "other_hours",
            _ => throw new ArgumentOutOfRangeException(nameof(answer), answer, "It has no code."),
        };
}
