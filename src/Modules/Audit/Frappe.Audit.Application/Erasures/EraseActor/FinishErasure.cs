using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

/// <summary>Says that nothing personal of them is left.</summary>
[System]
internal sealed record FinishErasure(ErasureId ErasureId, EntryCount Entries) : ICommand<Result>;
