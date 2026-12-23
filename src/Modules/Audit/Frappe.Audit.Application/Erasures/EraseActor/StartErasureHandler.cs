using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

internal sealed class StartErasureHandler(IErasureRepository erasures, TimeProvider time)
    : ICommandHandler<StartErasure, Result<ErasureId>>
{
    public ValueTask<Result<ErasureId>> Handle(StartErasure command, CancellationToken cancellationToken)
    {
        var erasure = Erasure.Start(command.Kind, command.Key, time.GetUtcNow());
        erasures.Add(erasure);
        return ValueTask.FromResult<Result<ErasureId>>(erasure.Id);
    }
}
