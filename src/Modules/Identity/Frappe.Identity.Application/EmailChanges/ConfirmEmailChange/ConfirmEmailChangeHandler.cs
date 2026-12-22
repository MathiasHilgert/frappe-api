using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>
/// The try is counted and committed before the code is compared. The account then changes its address, and the change
/// keeps the one it had, together.
/// </summary>
[ExternalEffect]
internal sealed class ConfirmEmailChangeHandler(
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICodes codes,
    ICodeFailures failures,
    ICommandHandler<CountEmailChangeTry, Result<CountedTry>> count,
    ICommandHandler<MoveAccount, Result<MovedAccount>> move,
    ICommandHandler<SettleEmailChange, Result> settle,
    ISubjectRepository subjects,
    IEmailChangeRepository changes,
    ICurrentPrincipal caller
) : ICommandHandler<ConfirmEmailChange, Result>
{
    public async ValueTask<Result> Handle(ConfirmEmailChange command, CancellationToken cancellationToken)
    {
        var result = await ConfirmAsync(command, cancellationToken);
        IdentityTelemetry.Code(CodePurpose.EmailChange, result.IsSuccess ? CodeOutcome.Accepted : CodeOutcome.Refused);
        return result;
    }

    private async ValueTask<Result> ConfirmAsync(ConfirmEmailChange command, CancellationToken cancellationToken)
    {
        var tried = await once.RunAsync(
            nameof(CountEmailChangeTry),
            token =>
                unitOfWork.RunAsync(
                    inner => count.Handle(new(caller.Subject(), command.EmailChangeId), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (tried.IsFailure)
            return tried.Error;

        if (!command.Code.IsSameAs(codes.Of(command.EmailChangeId, tried.Value.Number)))
            return CodeErrors.Rejected;

        var moved = await unitOfWork.RunAsync(
            token => MoveAsync(command.EmailChangeId, token),
            writesInbox: false,
            cancellationToken
        );

        if (moved.IsSuccess)
            await failures.ForgetAsync(tried.Value.Address, cancellationToken);

        // Another account took the address in the meantime. Whoever holds the code learns no more than one who guesses.
        return moved is { IsFailure: true, Error.Code: SubjectErrors.EmailTakenCode } ? CodeErrors.Rejected : moved;
    }

    private async ValueTask<Result> MoveAsync(EmailChangeId id, CancellationToken cancellationToken)
    {
        // The person first and then the change, as everybody who holds both. Whoever ends the sessions, tries another code
        // or presses twice waits their turn, and what is read is what the last of them left.
        if (await subjects.GetHeldAsync(caller.Subject(), cancellationToken) is null)
            return AccountErrors.NotFound;

        var change = await changes.GetHeldAsync(caller.Subject(), id, cancellationToken);
        if (change is not { NewEmail: { } email })
            return EmailChangeErrors.NotFound;

        // By this same code: the commit landed and its answer was lost, or somebody pressed twice.
        if (change.ConfirmedAt is not null)
            return Result.Success;

        var moved = await move.Handle(new(caller.Subject(), caller.Session(), email), cancellationToken);
        return moved.IsFailure
            ? moved.Error
            : await settle.Handle(new(id, moved.Value.Previous, moved.Value.At), cancellationToken);
    }
}
