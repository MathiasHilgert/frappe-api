using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseActor;

/// <summary>
/// The audit is emptied by a role of its own, which commits by itself. So what will be done is written down and committed
/// first: whatever stops half way, nobody was erased without somebody saying who asked and why.
/// </summary>
[ExternalEffect]
internal sealed class EraseActorHandler(
    IAuditorLog log,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICommandHandler<StartErasure, Result<ErasureId>> start,
    ICommandHandler<FinishErasure, Result> finish
) : ICommandHandler<EraseActor, Result<long>>
{
    public async ValueTask<Result<long>> Handle(EraseActor command, CancellationToken cancellationToken)
    {
        // The commit may land and its answer be lost: the same run writes each one down once.
        var started = await once.RunAsync(
            $"{nameof(StartErasure)}:{command.Kind.Value}:{command.Key.Value}",
            token =>
                unitOfWork.RunAsync(
                    inner => start.Handle(new(command.Kind, command.Key), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (started.IsFailure)
            return started.Error;

        var erased = await log.EraseAsync(new(command.Kind.Value, command.Key.Value), cancellationToken);
        if (!erased.IsWhole)
            return ErasureErrors.Incomplete;

        var finished = await unitOfWork.RunAsync(
            token => finish.Handle(new(started.Value, command.Kind, command.Key, new(erased.Entries)), token),
            writesInbox: false,
            cancellationToken
        );
        return finished.IsSuccess ? erased.Entries : finished.Error;
    }
}
