using Frappe.Audit.Application.Seals.StartAuditAgain;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Audit.Application.Seals.StartAuditAgain.StartAuditAgain;

namespace Frappe.Audit.Presentation.Seals.StartAuditAgain;

/// <summary>
/// <c>start-audit-again --reason "Restored the dump of Monday" --by Eva</c>, once, with every host stopped, after the
/// database was restored. Each thing that did not hold before is a line.
/// </summary>
[OperatorCommand("start-audit-again")]
internal sealed class StartAuditAgainCommand(
    ICommandHandler<Command, Result<RestartedAudit>> handler,
    IOperatorOutput output
) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = [];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        var started = await handler.Handle(new(), cancellationToken);
        if (started.IsFailure)
            return started.Error;

        foreach (var broken in started.Value.Broken)
            output.WriteLine(BrokenLine.Of(broken));

        output.WriteLine($"Seal {started.Value.Number.Value} covers all there is, and the next ones go on from it.");
        return Result.Success;
    }
}
