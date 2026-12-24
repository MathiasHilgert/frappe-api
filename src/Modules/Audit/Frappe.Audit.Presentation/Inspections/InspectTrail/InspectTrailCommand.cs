using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Audit.Application.Inspections.InspectTrail.InspectTrail;

namespace Frappe.Audit.Presentation.Inspections.InspectTrail;

/// <summary>
/// <c>show-audit --tenant 0198... --action widgets.archive_widget --reason "Called on Monday" --by Eva</c>. The tenant finds
/// in its audit that the support of the platform looked.
/// </summary>
[OperatorCommand("show-audit", InTenant = true)]
internal sealed class InspectTrailCommand(
    ICommandHandler<Command, Result<CursorPage<AuditLogEntry>>> handler,
    IOperatorOutput output
) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options => TrailOptions.Names;

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        var asked = TrailOptions.Read(options, (search, kind, result) => new Command(search, kind, result));
        if (asked.IsFailure)
            return asked.Error;

        var entries = await handler.Handle(asked.Value, cancellationToken);
        if (entries.IsFailure)
            return entries.Error;

        TrailWriter.Write(output, entries.Value);
        return Result.Success;
    }
}
