using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.StartAuditAgain;

/// <summary>
/// Seals the whole audit again, in a database that was restored from a dump or taken back to an earlier moment. From there
/// on the seals go on.
/// </summary>
[System]
internal sealed record StartAuditAgain : ICommand<Result<RestartedAudit>>;
