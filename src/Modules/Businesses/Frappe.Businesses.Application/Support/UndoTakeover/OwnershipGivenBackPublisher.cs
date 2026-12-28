using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.UndoTakeover;

internal sealed class OwnershipGivenBackPublisher : IPublisher<OwnershipGivenBack, OwnershipTransferredV1>
{
    public OwnershipTransferredV1 Map(OwnershipGivenBack domainEvent) =>
        new(
            domainEvent.BusinessId.Value,
            domainEvent.PreviousOwnerId.Value,
            domainEvent.PrimaryOwnerId.Value,
            domainEvent.GivenBackAt
        );
}
