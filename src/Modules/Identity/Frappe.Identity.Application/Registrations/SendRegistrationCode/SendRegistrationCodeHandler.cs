using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.SendRegistrationCode;

internal sealed class SendRegistrationCodeHandler(
    IRegistrationRepository registrations,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<SendRegistrationCode, Result<RegistrationResponse>>
{
    public async ValueTask<Result<RegistrationResponse>> Handle(
        SendRegistrationCode command,
        CancellationToken cancellationToken
    )
    {
        if (await registrations.GetHeldAsync(command.RegistrationId, cancellationToken) is not { } registration)
            return RegistrationErrors.NotFound;

        // The commit may land and its answer be lost: the code was sent then, a moment ago, and it was this request.
        var before = await once.RunAsync(
            nameof(EmailCode.SentAt),
            _ => ValueTask.FromResult(registration.Code.SentAt),
            cancellationToken
        );
        if (registration.Code.SentAt != before)
        {
            afterCommit.MeasureAsked(CodePurpose.Registration);
            return RegistrationResponse.Of(registration);
        }

        var sent = registration.SendCodeAgain(time.GetUtcNow());
        if (sent.IsFailure)
            return sent.Error;

        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(registration.Email!, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        afterCommit.MeasureAsked(CodePurpose.Registration);
        return RegistrationResponse.Of(registration);
    }
}
