using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.SealAudit;

/// <summary>Seals what was written since the last time, also when it is nothing, and keeps a copy outside.</summary>
[System]
internal sealed record SealAudit : ICommand<Result>;
