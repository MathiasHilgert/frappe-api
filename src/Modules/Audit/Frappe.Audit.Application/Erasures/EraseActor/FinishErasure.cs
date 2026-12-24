using Frappe.Audit.Domain;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

/// <summary>Says that nothing personal of them is left.</summary>
/// <param name="ErasureId">What was written down before.</param>
/// <param name="Kind">The kind of actor that was erased.</param>
/// <param name="Key">Which one.</param>
/// <param name="Entries">How many entries were theirs.</param>
[System]
internal sealed record FinishErasure(ErasureId ErasureId, AuditKey Kind, AuditKey Key, EntryCount Entries)
    : ICommand<Result>;
