using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Passwords;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>
/// The password is looked up first, so one that is refused spends no try. The try is counted and committed before the
/// code is compared. The password then changes, every session ends and a new one opens, all together.
/// </summary>
[ExternalEffect]
internal sealed class ConfirmPasswordResetHandler(
    ILeakedPasswords leaked,
    IPasswordHasher hasher,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICodes codes,
    ICodeFailures failures,
    ICommandHandler<CountPasswordResetTry, Result<CountedTry>> count,
    ICommandHandler<ResetPassword, Result<SessionHolder>> reset,
    ICommandHandler<UsePasswordReset, Result> use,
    SessionOpener sessions
) : ICommandHandler<ConfirmPasswordReset, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        ConfirmPasswordReset command,
        CancellationToken cancellationToken
    )
    {
        if (await once.IsLeakedAsync(leaked, command.Password, cancellationToken))
            return NewPassword.Leaked;

        var result = await ConfirmAsync(command, cancellationToken);
        IdentityTelemetry.Code(
            CodePurpose.PasswordReset,
            result.IsSuccess ? CodeOutcome.Accepted : CodeOutcome.Refused
        );
        return result;
    }

    private async ValueTask<Result<SessionResponse>> ConfirmAsync(
        ConfirmPasswordReset command,
        CancellationToken cancellationToken
    )
    {
        var tried = await once.RunAsync(
            nameof(CountPasswordResetTry),
            token =>
                unitOfWork.RunAsync(
                    inner => count.Handle(new(command.PasswordResetId), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (tried.IsFailure)
            return tried.Error;

        if (!command.Code.IsSameAs(codes.Of(command.PasswordResetId, tried.Value.Number)))
            return CodeErrors.Rejected;

        var hash = await hasher.HashAsync(command.Password, cancellationToken);
        var opened = await sessions.OpenAsync(
            async token =>
            {
                var holder = await reset.Handle(new(tried.Value.Address, hash), token);
                if (holder.IsFailure)
                    return holder;

                var used = await use.Handle(new(command.PasswordResetId, tried.Value.Address), token);
                return used.IsFailure ? used.Error : holder;
            },
            SignInMethod.EmailCode,
            command.Device,
            cancellationToken
        );
        if (opened.IsSuccess)
            await failures.ForgetAsync(tried.Value.Address, cancellationToken);

        return opened;
    }
}
