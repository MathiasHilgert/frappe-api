using Frappe.Audit.Domain;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

/// <summary>Writes down that somebody will be erased.</summary>
[System]
internal sealed record StartErasure(AuditKey Kind, AuditKey Key) : ICommand<Result<ErasureId>>;
