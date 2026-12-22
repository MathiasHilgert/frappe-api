using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Recoveries.GiveAccountBack;

/// <summary>The account goes back and what was done is written down, in one unit of work.</summary>
internal sealed class GiveAccountBackHandler(
    IEmailChangeRepository changes,
    ISubjectRepository subjects,
    ISessionRepository sessions,
    IAccountRecoveryRepository recoveries,
    ICodeFailures failures,
    IOncePerRun once,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<GiveAccountBack, Result>
{
    public async ValueTask<Result> Handle(GiveAccountBack command, CancellationToken cancellationToken)
    {
        // With no password left a code is the only way in. Whoever had the account may have spent the tries of the
        // address, to keep its owner out.
        await afterCommit.RunAsync(
            async token => await failures.ForgetAsync(command.Previous, token),
            cancellationToken
        );

        // The commit may land and its answer be lost: it was done, and whoever ran it must not be told otherwise.
        var id = await once.RunAsync(
            nameof(AccountRecoveryId),
            _ => ValueTask.FromResult(AccountRecoveryId.New()),
            cancellationToken
        );
        if (await recoveries.HasAsync(id, cancellationToken))
            return Result.Success;

        var after = time.GetUtcNow() - EmailChange.GiveBackPeriod;
        if (await changes.FindByPreviousAsync(command.Previous, after, cancellationToken) is not { } change)
            return RecoveryErrors.NothingToGiveBack;

        // Read first, to say it plainly. The database still tells when another account takes the address meanwhile.
        var holder = await subjects.FindByEmailAsync(command.Previous, cancellationToken);
        if (holder is not null)
            return holder.Id == change.SubjectId ? RecoveryErrors.NothingToGiveBack : RecoveryErrors.AddressInUse;

        if (await subjects.GetHeldAsync(change.SubjectId, cancellationToken) is not { } subject)
            return AccountErrors.NotFound;

        // Somebody else gave it back while this waited for its turn.
        if (subject.Account?.Email == command.Previous)
            return RecoveryErrors.NothingToGiveBack;

        var now = time.GetKeptNow();
        subject.GiveBackTo(command.Previous, change.ConfirmedAt!.Value, now);
        await sessions.RemoveAllAsync(subject.Id, cancellationToken);
        await changes.RemovePendingAsync(subject.Id, cancellationToken);
        recoveries.Add(AccountRecovery.Record(id, change, command.Reason, command.Operator, now));
        return Result.Success;
    }
}
