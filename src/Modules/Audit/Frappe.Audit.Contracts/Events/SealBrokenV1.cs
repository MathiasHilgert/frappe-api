using Frappe.Platform.Contracts;

namespace Frappe.Audit.Contracts.Events;

/// <summary>The audit is not what was sealed: an entry or a seal was changed, added or taken away.</summary>
/// <param name="Seal">The number of the seal.</param>
/// <param name="Problem">What is wrong with it, by its code: <c>content</c>, <c>count</c>, <c>chain</c>.</param>
/// <param name="FoundAt">When it was found, and not when it was done.</param>
[Event("audit.seal.broken", IsGlobal = true)]
public sealed record SealBrokenV1(long Seal, string Problem, DateTimeOffset FoundAt) : IIntegrationEvent;
