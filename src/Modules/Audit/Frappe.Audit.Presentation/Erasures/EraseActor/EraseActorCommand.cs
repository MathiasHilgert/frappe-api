using Frappe.Audit.Domain;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Audit.Application.Erasures.EraseActor.EraseActor;

namespace Frappe.Audit.Presentation.Erasures.EraseActor;

/// <summary>
/// <c>erase-from-audit --actor-type person --actor-id 7f3a... --reason "Asked on Monday" --by Eva</c>: their name, their
/// reasons and where they were. What they did stays, with their id.
/// </summary>
[OperatorCommand("erase-from-audit")]
internal sealed class EraseActorCommand(ICommandHandler<Command, Result<long>> handler, IOperatorOutput output)
    : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = ["actor-type", "actor-id"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var kind = v.Field("actor-type", AuditKey.Create(options.GetValueOrDefault("actor-type")));
        var key = v.Field("actor-id", AuditKey.Create(options.GetValueOrDefault("actor-id")));
        var command = v.Build(() => new Command(kind, key));
        if (command.IsFailure)
            return command.Error;

        if (string.Equals(command.Value.Kind.Value, ActorReference.TenantType, StringComparison.Ordinal))
            return ErasureErrors.NotByHand;

        var erased = await handler.Handle(command.Value, cancellationToken);
        if (erased.IsFailure)
            return erased.Error;

        output.WriteLine(
            erased.Value == 0
                ? "0 entries were theirs. If there should be some, look at the kind and the id: they are as the audit shows them, like person."
                : $"{erased.Value} entries were theirs. What they did stays, with their id, and so does what others wrote about them."
        );
        return Result.Success;
    }
}
