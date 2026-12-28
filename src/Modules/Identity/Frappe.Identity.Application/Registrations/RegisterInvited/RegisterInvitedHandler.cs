using Frappe.Identity.Application.Passwords;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

/// <summary>
/// The link is checked before anything that costs: whoever has none makes nobody ask an outside service, nor make a
/// hash that takes its time. It is checked once however often the platform runs this again: by then the address may have
/// the very account that this made.
/// </summary>
[ExternalEffect]
internal sealed class RegisterInvitedHandler(
    ILeakedPasswords leaked,
    IPasswordHasher hasher,
    ICurrentLocale current,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICodeFailures failures,
    IQueryHandler<ProveAddress, Result<ProvenEmail>> prove,
    ICommandHandler<CreateInvitedAccount, Result<SessionHolder>> create,
    SessionOpener sessions
) : ICommandHandler<RegisterInvited, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(RegisterInvited command, CancellationToken cancellationToken)
    {
        var proven = await once.RunAsync(
            nameof(ProveAddress),
            token =>
                unitOfWork.RunAsync(
                    inner => prove.Handle(new(command.Token, command.Terms, command.Privacy), inner),
                    writesInbox: false,
                    token
                ),
            cancellationToken
        );
        if (proven.IsFailure)
            return proven.Error;

        if (await once.IsLeakedAsync(leaked, command.Password, cancellationToken))
            return NewPassword.Leaked;

        Registrant registrant = new(
            command.GivenName,
            command.FamilyName,
            proven.Value.Email,
            current.Locale,
            command.Terms,
            command.Privacy
        );
        var hash = await hasher.HashAsync(command.Password, cancellationToken);
        var opened = await sessions.OpenAsync(
            token => create.Handle(new(proven.Value.Link, registrant, hash), token),
            SignInMethod.AddressProof,
            command.Device,
            cancellationToken
        );

        // The wrong codes were tried by somebody else, or by them before they had a link.
        if (opened.IsSuccess)
            await failures.ForgetAsync(proven.Value.Email, cancellationToken);

        // The same link was used at the same time: whichever of the two is told first, the address has an account now.
        return opened is { IsFailure: true, Error.Code: SubjectErrors.EmailTakenCode or SubjectErrors.LinkUsedCode }
            ? RegistrationErrors.AccountExists
            : opened;
    }
}
