using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Branches;

internal sealed class BranchChangedPublisher : IPublisher<BranchChanged, BranchChangedV1>
{
    public BranchChangedV1 Map(BranchChanged domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ChangedAt, PublishedBranch.Of(domainEvent.Branch));
}
