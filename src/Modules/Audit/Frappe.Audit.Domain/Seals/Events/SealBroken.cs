using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Seals.Events;

/// <summary>The audit is not what was sealed: somebody changed it, or lost some of it.</summary>
[Metric("audit.seal.broken")]
internal sealed record SealBroken(SealNumber Number, string Problem, DateTimeOffset FoundAt) : IDomainEvent;
