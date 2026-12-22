using Frappe.Identity.Application.Passwords;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.Register;

/// <summary>
/// Asks an outside service and makes a hash that takes its time, both with no transaction open. It never looks whether
/// the address has an account: whoever writes the mail does, so neither the answer nor its time tells.
/// </summary>
[ExternalEffect]
internal sealed class RegisterHandler(
    ILeakedPasswords leaked,
    IPasswordHasher hasher,
    ICurrentLocale current,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICommandHandler<StartRegistration, Result<RegistrationResponse>> start
) : ICommandHandler<Register, Result<RegistrationResponse>>
{
    public async ValueTask<Result<RegistrationResponse>> Handle(Register command, CancellationToken cancellationToken)
    {
        if (await once.IsLeakedAsync(leaked, command.Password, cancellationToken))
            return NewPassword.Leaked;

        Registrant registrant = new(
            command.GivenName,
            command.FamilyName,
            command.Email,
            current.Locale,
            command.Terms,
            command.Privacy
        );
        var hash = await hasher.HashAsync(command.Password, cancellationToken);
        return await unitOfWork.RunAsync(
            token => start.Handle(new(registrant, hash), token),
            writesInbox: false,
            cancellationToken
        );
    }
}
