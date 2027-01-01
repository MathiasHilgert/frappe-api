using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

/// <summary>
/// The code is tried first. The account and its first session are then made together, or neither is.
/// </summary>
[ExternalEffect]
internal sealed class ConfirmRegistrationHandler(
    CodeTries tries,
    ICodeFailures failures,
    ICommandHandler<CountRegistrationTry, Result<CountedTry>> count,
    ICommandHandler<CreateAccount, Result<SessionHolder>> create,
    SessionOpener sessions
) : ICommandHandler<ConfirmRegistration, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        ConfirmRegistration command,
        CancellationToken cancellationToken
    )
    {
        var result = await ConfirmAsync(command, cancellationToken);
        IdentityTelemetry.CodeTried(CodePurpose.Registration, result);
        return result;
    }

    private async ValueTask<Result<SessionResponse>> ConfirmAsync(
        ConfirmRegistration command,
        CancellationToken cancellationToken
    )
    {
        var tried = await tries.TakeAsync(
            count,
            new CountRegistrationTry(command.RegistrationId),
            command.Code,
            (codes, number) => codes.Of(command.RegistrationId, number),
            cancellationToken
        );
        if (tried.IsFailure)
            return tried.Error;

        var opened = await sessions.OpenAsync(
            token => create.Handle(new(command.RegistrationId), token),
            SignInMethod.EmailCode,
            command.Device,
            cancellationToken
        );

        if (opened.IsSuccess)
            await failures.ForgetAsync(tried.Value.Address, cancellationToken);

        // The registration was used already, or the address got an account in the meantime. Whoever holds the code is
        // told no more than somebody who guesses.
        return opened is { IsFailure: true, Error.Code: SubjectErrors.ExistsCode or SubjectErrors.EmailTakenCode }
            ? CodeErrors.Rejected
            : opened;
    }
}
