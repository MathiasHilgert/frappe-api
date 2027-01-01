using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Profiles.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Profiles;

internal sealed class BranchProfileChangedPublisher : IPublisher<BranchProfileChanged, BranchProfileChangedV1>
{
    public BranchProfileChangedV1 Map(BranchProfileChanged domainEvent) =>
        new(domainEvent.BranchId.Value, domainEvent.ChangedAt, PublishedProfile.Of(domainEvent.Profile));
}
