using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Holidays.AskHolidays;

internal sealed class HolidayRemindedPublisher : IPublisher<HolidayReminded, HolidayAskedV1>
{
    public HolidayAskedV1 Map(HolidayReminded domainEvent) =>
        new(
            domainEvent.Holiday.Calendar,
            domainEvent.Holiday.Key,
            domainEvent.Holiday.Day,
            [.. domainEvent.Branches.Select(branch => branch.Value)],
            IsReminder: true
        );
}
