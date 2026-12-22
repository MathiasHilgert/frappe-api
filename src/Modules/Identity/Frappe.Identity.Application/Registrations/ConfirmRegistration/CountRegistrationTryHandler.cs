using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

internal sealed class CountRegistrationTryHandler(
    IRegistrationRepository registrations,
    ICodeFailures failures,
    IOncePerRun once,
    TimeProvider time
) : ICommandHandler<CountRegistrationTry, Result<CountedTry>>
{
    public async ValueTask<Result<CountedTry>> Handle(CountRegistrationTry command, CancellationToken cancellationToken)
    {
        if (await registrations.GetHeldAsync(command.RegistrationId, cancellationToken) is not { } registration)
            return RegistrationErrors.NotFound;

        var attempt = await once.NameTryAsync(cancellationToken);
        var counted = registration.CountTry(attempt, time.GetUtcNow());
        if (counted.IsFailure)
            return counted.Error;

        var refused = await once.RunAsync(
            nameof(ICodeFailures),
            async token => await failures.CountAsync(registration.Email!, token),
            cancellationToken
        );
        return refused is { } wait
            ? CodeErrors.TooManyFailures(wait)
            : new CountedTry(registration.Code.Number, registration.Email!);
    }
}
