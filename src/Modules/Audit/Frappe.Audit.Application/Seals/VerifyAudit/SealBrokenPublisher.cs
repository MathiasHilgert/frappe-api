using Frappe.Audit.Contracts.Events;
using Frappe.Audit.Domain.Seals.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Audit.Application.Seals.VerifyAudit;

internal sealed class SealBrokenPublisher : IPublisher<SealBroken, SealBrokenV1>
{
    public SealBrokenV1 Map(SealBroken domainEvent) =>
        new(domainEvent.Number.Value, domainEvent.Problem, domainEvent.FoundAt);
}
