using Frappe.Audit.Domain;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

/// <summary>Empties the audit of what is personal of an actor. It gives how many entries were theirs.</summary>
[System]
internal sealed record EraseActor(AuditKey Kind, AuditKey Key) : ICommand<Result<long>>;
