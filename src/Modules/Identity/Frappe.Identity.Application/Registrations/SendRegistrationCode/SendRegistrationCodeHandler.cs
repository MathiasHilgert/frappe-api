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
        if (await registrations.GetAsync(command.RegistrationId, cancellationToken) is not { } registration)
            return RegistrationErrors.NotFound;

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

        afterCommit.Run(() => IdentityTelemetry.Code(CodePurpose.Registration, CodeOutcome.Asked));
        return RegistrationResponse.Of(registration);
    }
}
