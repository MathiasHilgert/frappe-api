using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Attention.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Branches.Application.Attention.LookAtBranches;

internal sealed class BranchAttentionNeededPublisher : IPublisher<AttentionNeeded, BranchAttentionNeededV1>
{
    public BranchAttentionNeededV1 Map(AttentionNeeded domainEvent) =>
        new(domainEvent.BranchId.Value, CodeOf(domainEvent.What));

    private static string CodeOf(AttentionReason what) =>
        what switch
        {
            AttentionReason.NoContact => "no_contact",
            AttentionReason.NoStopsAhead => "no_stops_ahead",
            AttentionReason.ClosedWithoutEnd => "closed_without_end",
            AttentionReason.LongInPreparation => "long_in_preparation",
            _ => throw new ArgumentOutOfRangeException(nameof(what), what, "It has no code."),
        };
}
