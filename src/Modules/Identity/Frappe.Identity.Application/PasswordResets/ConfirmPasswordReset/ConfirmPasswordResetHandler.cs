using Frappe.Identity.Application.Codes;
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
    ICommandHandler<CountPasswordResetTry, Result<int>> count,
    ICommandHandler<ResetPassword, Result<SubjectId>> reset,
    SessionOpener sessions
) : ICommandHandler<ConfirmPasswordReset, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        ConfirmPasswordReset command,
        CancellationToken cancellationToken
    )
    {
        if (await leaked.HasAsync(command.Password, cancellationToken))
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
        var number = await once.RunAsync(
            nameof(CountPasswordResetTry),
            token =>
                unitOfWork.RunAsync(
                    inner => count.Handle(new(command.PasswordResetId), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (number.IsFailure)
            return number.Error;

        if (!command.Code.IsSameAs(codes.Of(command.PasswordResetId, number.Value)))
            return CodeErrors.Rejected;

        var hash = await hasher.HashAsync(command.Password, cancellationToken);
        return await sessions.OpenAsync(
            token => reset.Handle(new(command.PasswordResetId, hash), token),
            SignInMethod.EmailCode,
            command.Device,
            provenAt: null,
            cancellationToken
        );
    }
}
