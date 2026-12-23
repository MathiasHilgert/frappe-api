using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Entries;

/// <summary>One thing that happened, as somebody of the tenant reads it.</summary>
/// <param name="Id">Which one.</param>
/// <param name="OccurredAt">When.</param>
/// <param name="Kind">What it tells.</param>
/// <param name="Result">How it ended.</param>
/// <param name="Action">What was done, or asked for.</param>
/// <param name="OperationId">The run it belongs to: one request may leave several entries.</param>
/// <param name="Actor">Who did it.</param>
/// <param name="Initiator">Who started it, when it is not who did it.</param>
/// <param name="Device">The browser and the system it was done from.</param>
/// <param name="Reason">Why, when somebody said it.</param>
/// <param name="Repeated">
/// How many times, at least: more than one when a repetition is told once, at its end. A count the platform loses half way is
/// told as what it still knows.
/// </param>
/// <param name="Targets">The things it is about. A list shows the first ones.</param>
/// <param name="TargetCount">How many things it is about.</param>
internal sealed record AuditEntryResponse(
    Guid Id,
    DateTimeOffset OccurredAt,
    AuditEntryKind Kind,
    AuditEntryResult Result,
    AuditEntryText Action,
    Guid OperationId,
    AuditEntryActor Actor,
    AuditEntryActor? Initiator,
    string? Device,
    string? Reason,
    int Repeated,
    IReadOnlyList<AuditEntryTarget> Targets,
    int TargetCount
)
{
    // A personal value never appears in a log or a debugger string.
    public override string ToString() => $"{Kind} {Action.Code} {Id}";
}
