using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

internal sealed class StartErasureHandler(IErasureRepository erasures, IAuditSeals seals, TimeProvider time)
    : ICommandHandler<StartErasure, Result<ErasureId>>
{
    public ValueTask<Result<ErasureId>> Handle(StartErasure command, CancellationToken cancellationToken)
    {
        var id = ErasureId.New();
        var now = time.GetUtcNow();
        var signature = seals.SignErasure(id.Value, new(command.Kind.Value, command.Key.Value), now);
        var erasure = Erasure.Start(id, command.Kind, command.Key, signature, now);
        erasures.Add(erasure);
        return ValueTask.FromResult<Result<ErasureId>>(erasure.Id);
    }
}
