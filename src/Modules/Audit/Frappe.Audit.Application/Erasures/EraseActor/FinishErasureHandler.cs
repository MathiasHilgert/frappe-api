using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

internal sealed class FinishErasureHandler(IErasureRepository erasures, TimeProvider time)
    : ICommandHandler<FinishErasure, Result>
{
    public async ValueTask<Result> Handle(FinishErasure command, CancellationToken cancellationToken)
    {
        if (await erasures.GetAsync(command.ErasureId, cancellationToken) is not { } erasure)
            return ErasureErrors.NotFound(command.ErasureId);

        erasure.Finish(command.Entries.Value, time.GetUtcNow());
        return Result.Success;
    }
}
