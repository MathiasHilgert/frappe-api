using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Branches.SetLastDay;

internal sealed class BranchLastDayChangedPublisher : IPublisher<BranchLastDayChanged, BranchLastDayChangedV1>
{
    public BranchLastDayChangedV1 Map(BranchLastDayChanged domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ChangedAt, PublishedBranch.Of(domainEvent.Branch));
}
