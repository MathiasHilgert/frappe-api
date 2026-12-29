using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Schedules;

internal sealed class ScheduleLiveChangedPublisher : IPublisher<ScheduleLiveChanged, ScheduleLiveChangedV1>
{
    public ScheduleLiveChangedV1 Map(ScheduleLiveChanged domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ChangedAt, PublishedSchedule.Of(domainEvent.Schedule));
}
