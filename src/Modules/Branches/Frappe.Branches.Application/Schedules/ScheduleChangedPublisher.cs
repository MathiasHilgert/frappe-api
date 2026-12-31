using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Schedules;

internal sealed class ScheduleChangedPublisher : IPublisher<ScheduleChanged, ScheduleChangedV1>
{
    public ScheduleChangedV1 Map(ScheduleChanged domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ChangedAt, PublishedSchedule.Of(domainEvent.Schedule));
}
