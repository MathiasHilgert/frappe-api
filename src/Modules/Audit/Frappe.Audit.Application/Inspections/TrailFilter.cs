using Frappe.Audit.Domain.Inspections;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Inspections;

/// <summary>What is looked for, as the audit is asked for it.</summary>
internal static class TrailFilter
{
    public static AuditLogFilter Of(TrailSearch search, AuditEntryKind? kind, AuditEntryResult? result) =>
        new()
        {
            Kinds = kind is { } one ? [one] : Enum.GetValues<AuditEntryKind>(),
            EntryId = search.Entry?.Value,
            From = search.From,
            To = search.To,
            ActorType = search.ActorType?.Value,
            ActorId = search.ActorId?.Value,
            TargetType = search.TargetType?.Value,
            TargetId = search.TargetId?.Value,
            Action = search.Action?.Value,
            Result = result,
            OperationId = search.OperationId?.Value,
        };
}
