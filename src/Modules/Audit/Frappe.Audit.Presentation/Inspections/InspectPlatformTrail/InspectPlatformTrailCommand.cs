using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Query = Frappe.Audit.Application.Inspections.InspectPlatformTrail.InspectPlatformTrail;

namespace Frappe.Audit.Presentation.Inspections.InspectPlatformTrail;

/// <summary>
/// <c>show-platform-audit --kind session --result failure --reason "Attack of Monday" --by Eva</c>: what is of no tenant,
/// such as accounts, sessions, and what was done with these commands.
/// </summary>
[OperatorCommand("show-platform-audit")]
internal sealed class InspectPlatformTrailCommand(
    IQueryHandler<Query, Result<CursorPage<AuditLogEntry>>> handler,
    IOperatorOutput output
) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options => TrailOptions.Names;

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        var asked = TrailOptions.Read(options, (search, kind, result) => new Query(search, kind, result));
        if (asked.IsFailure)
            return asked.Error;

        var entries = await handler.Handle(asked.Value, cancellationToken);
        if (entries.IsFailure)
            return entries.Error;

        TrailWriter.Write(output, entries.Value);
        return Result.Success;
    }
}
