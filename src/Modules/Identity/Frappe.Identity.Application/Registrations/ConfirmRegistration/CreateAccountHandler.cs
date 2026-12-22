using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

internal sealed class CreateAccountHandler(
    IRegistrationRepository registrations,
    ISubjectRepository subjects,
    TimeProvider time
) : ICommandHandler<CreateAccount, Result<SessionHolder>>
{
    public async ValueTask<Result<SessionHolder>> Handle(CreateAccount command, CancellationToken cancellationToken)
    {
        if (await registrations.GetAsync(command.RegistrationId, cancellationToken) is not { } registration)
            return RegistrationErrors.NotFound;

        // The database tells whether the address is free: two codes of one address may be given at once.
        var subject = Subject.Register(registration, time.GetUtcNow());
        subjects.Add(subject);
        return SessionHolder.Of(subject);
    }
}
