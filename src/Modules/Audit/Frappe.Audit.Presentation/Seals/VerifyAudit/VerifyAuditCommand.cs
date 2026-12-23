using System.Text.Json;
using Frappe.Audit.Application.Seals.VerifyAudit;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Audit.Application.Seals.VerifyAudit.VerifyAudit;

namespace Frappe.Audit.Presentation.Seals.VerifyAudit;

/// <summary>
/// <c>verify-audit --from 1 --reason "Yearly review" --by Eva</c>: each thing that does not hold is a line, and the last one
/// says how many seals were read, until when everything is in one, how many of them could only be checked by their signature, whoever was erased and explains
/// that something is not there, and the key anybody can check them with. With no <c>--from</c> it does what the job of each
/// day does.
/// </summary>
[OperatorCommand("verify-audit")]
internal sealed class VerifyAuditCommand(ICommandHandler<Command, Result<AuditVerdict>> handler, IOperatorOutput output)
    : IOperatorCommand
{
    private static readonly JsonSerializerOptions Lines = new(JsonSerializerDefaults.Web);

    public IReadOnlyCollection<string> Options { get; } = ["from", "to"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var from = v.Field("from", SealNumber.Optional(options.GetValueOrDefault("from")));
        var to = v.Field("to", SealNumber.Optional(options.GetValueOrDefault("to")));
        var command = v.Build(() => new Command(from, to));
        if (command.IsFailure)
            return command.Error;

        var verdict = await handler.Handle(command.Value, cancellationToken);
        if (verdict.IsFailure)
            return verdict.Error;

        var found = verdict.Value.Found;
        foreach (var broken in found.Broken)
            output.WriteLine(BrokenLine.Of(broken));

        output.WriteLine(
            JsonSerializer.Serialize(
                new
                {
                    verdict.Value.Seals,
                    isWhole = found.Broken.Count == 0,
                    sealedUntil = verdict.Value.Reaches,
                    found.OnlySigned,
                    found.Erased,
                    verdict.Value.PublicKey,
                },
                Lines
            )
        );
        return Result.Success;
    }
}
