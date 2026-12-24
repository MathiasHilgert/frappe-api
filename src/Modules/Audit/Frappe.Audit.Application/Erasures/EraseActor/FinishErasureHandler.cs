using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

internal sealed class FinishErasureHandler(IErasureRepository erasures, IAuditSeals seals, TimeProvider time)
    : ICommandHandler<FinishErasure, Result>
{
    public async ValueTask<Result> Handle(FinishErasure command, CancellationToken cancellationToken)
    {
        // What is signed is who was erased, and never who the database says: its owner would have anybody signed.
        if (
            await erasures.GetAsync(command.ErasureId, cancellationToken) is not { } erasure
            || erasure.ActorKind != command.Kind
            || erasure.ActorKey != command.Key
        )
            return ErasureErrors.NotFound(command.ErasureId);

        var now = time.GetUtcNow();
        ActorReference actor = new(command.Kind.Value, command.Key.Value);
        erasure.Finish(command.Entries.Value, seals.SignErasure(command.ErasureId.Value, actor, now), now);
        return Result.Success;
    }
}
