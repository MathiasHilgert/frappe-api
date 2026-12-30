using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Triggers;

namespace Frappe.Audit.Presentation.Inspections;

/// <summary>
/// Writes each entry as a line of JSON, with its codes and its addresses: somebody looks for something in it with
/// <c>jq</c>, or keeps it. The last line says how to go on, when there is more.
/// </summary>
internal static class TrailWriter
{
    public static void Write(IOperatorOutput output, CursorPage<AuditLogEntry> page)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(page);
        foreach (var entry in page.Items)
        {
            output.WriteJson(
                new
                {
                    entry.Id,
                    entry.OccurredAt,
                    entry.Kind,
                    entry.Result,
                    entry.Action,
                    entry.OperationId,
                    Actor = Named(entry.Actor),
                    Initiator = entry.Initiator is { } initiator ? Named(initiator) : null,
                    entry.Address,
                    entry.Device,
                    entry.Reason,
                    entry.Repeated,
                    entry.Targets,
                    entry.TargetCount,
                }
            );
        }

        // Whoever was shown a part would otherwise take it for all there is.
        if (page.NextCursor is { } next)
            output.WriteJson(new { more = $"--after {next}" });
    }

    private static object Named(Actor actor) =>
        new
        {
            actor.Type,
            actor.Id,
            actor.Name,
        };
}
