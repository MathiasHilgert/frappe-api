using Frappe.Audit.Contracts.Events;
using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Retention.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Audit.Application.Retention.KeepPeriods;

internal sealed class PeriodPurgedPublisher : IPublisher<PeriodPurged, PeriodPurgedV1>
{
    public PeriodPurgedV1 Map(PeriodPurged domainEvent) =>
        new(NameOf(domainEvent.Kind), domainEvent.Starts, domainEvent.Entries, domainEvent.PurgedAt);

    // Written here and not from the name of the constant: a contract does not change because a class did.
    private static string NameOf(KeptKind kind) =>
        kind switch
        {
            KeptKind.Activity => "activity",
            KeptKind.Access => "access",
            KeptKind.Address => "address",
            KeptKind.Device => "device",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "It has no name in the contract."),
        };
}
