using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Attention.Events;

/// <summary>A branch needs something that its owner may not know.</summary>
[Metric("branches.branch.attention_needed", Labels = [nameof(What)])]
internal sealed record AttentionNeeded(BranchId BranchId, AttentionReason What, DateTimeOffset NeededAt) : IDomainEvent;
