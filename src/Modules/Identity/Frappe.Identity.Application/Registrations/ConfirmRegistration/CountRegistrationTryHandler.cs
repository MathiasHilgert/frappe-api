using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

internal sealed class CountRegistrationTryHandler(IRegistrationRepository registrations, TimeProvider time)
    : ICommandHandler<CountRegistrationTry, Result<int>>
{
    public async ValueTask<Result<int>> Handle(CountRegistrationTry command, CancellationToken cancellationToken)
    {
        if (await registrations.GetAsync(command.RegistrationId, cancellationToken) is not { } registration)
            return RegistrationErrors.NotFound;

        var counted = registration.CountTry(time.GetUtcNow());
        return counted.IsFailure ? counted.Error : registration.Code.Number;
    }
}
