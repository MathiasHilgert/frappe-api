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
/// The try is counted and committed before the code is compared: a thousand requests at once get five tries, like a
/// thousand one after another. It is counted once however often the platform has to run this again. The account and its
/// first session are then made together, or neither is.
/// </summary>
[ExternalEffect]
internal sealed class ConfirmRegistrationHandler(
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICodes codes,
    ICommandHandler<CountRegistrationTry, Result<int>> count,
    ICommandHandler<CreateAccount, Result<SubjectId>> create,
    ICommandHandler<OpenSession, Result<SessionResponse>> open
) : ICommandHandler<ConfirmRegistration, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        ConfirmRegistration command,
        CancellationToken cancellationToken
    )
    {
        var result = await ConfirmAsync(command, cancellationToken);
        IdentityTelemetry.Code(CodePurpose.Registration, result.IsSuccess ? CodeOutcome.Accepted : CodeOutcome.Refused);
        return result;
    }

    private async ValueTask<Result<SessionResponse>> ConfirmAsync(
        ConfirmRegistration command,
        CancellationToken cancellationToken
    )
    {
        var number = await once.RunAsync(
            nameof(CountRegistrationTry),
            token =>
                unitOfWork.RunAsync(
                    inner => count.Handle(new(command.RegistrationId), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (number.IsFailure)
            return number.Error;

        var sent = codes.Of(command.RegistrationId, number.Value);
        if (!command.Code.IsSameAs(sent))
            return CodeErrors.Rejected;

        var opened = await unitOfWork.RunAsync(
            async token =>
            {
                var subject = await create.Handle(new(command.RegistrationId), token);
                return subject.IsFailure
                    ? subject.Error
                    : await open.Handle(new(subject.Value, SignInMethod.EmailCode, command.Device), token);
            },
            writesInbox: false,
            cancellationToken
        );

        // The registration was used already, or the address got an account in the meantime. Whoever holds the code is
        // told no more than somebody who guesses.
        return opened is { IsFailure: true, Error.Code: SubjectErrors.ExistsCode or SubjectErrors.EmailTakenCode }
            ? CodeErrors.Rejected
            : opened;
    }
}
