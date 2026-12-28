using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Transfers.AcceptOwnershipTransfer;

internal sealed class OwnershipTransferredPublisher : IPublisher<OwnershipTransferred, OwnershipTransferredV1>
{
    public OwnershipTransferredV1 Map(OwnershipTransferred domainEvent) =>
        new(
            domainEvent.BusinessId.Value,
            domainEvent.PreviousOwnerId.Value,
            domainEvent.PrimaryOwnerId.Value,
            domainEvent.TransferredAt
        );
}
