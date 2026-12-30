using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Holidays.PublishHolidayUnanswered;

internal sealed class HolidayUnansweredPublisher : IPublisher<HolidayUnanswered, HolidayUnansweredV1>
{
    public HolidayUnansweredV1 Map(HolidayUnanswered domainEvent) =>
        new(domainEvent.Holiday.Calendar, domainEvent.Holiday.Key, domainEvent.Holiday.Day, domainEvent.BranchId.Value);
}
