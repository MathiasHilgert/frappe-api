using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Branches.LaunchBranch;

internal sealed class BranchLaunchedPublisher : IPublisher<BranchLaunched, BranchLaunchedV1>
{
    public BranchLaunchedV1 Map(BranchLaunched domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.LaunchedAt, PublishedBranch.Of(domainEvent.Branch));
}
