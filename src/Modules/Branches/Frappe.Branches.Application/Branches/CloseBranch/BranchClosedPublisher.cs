using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Branches.CloseBranch;

internal sealed class BranchClosedPublisher : IPublisher<BranchClosed, BranchClosedV1>
{
    public BranchClosedV1 Map(BranchClosed domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ClosedAt, PublishedBranch.Of(domainEvent.Branch));
}
