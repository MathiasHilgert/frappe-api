using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

/// <summary>
/// The password changes and every session ends in one write. The one that asks is proven at that same moment, in the
/// same transaction, so it is the only one that goes on.
/// </summary>
[ExternalEffect]
internal sealed class ChangePasswordHandler(
    ILeakedPasswords leaked,
    IPasswordHasher hasher,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ICommandHandler<SetPassword, Result<DateTimeOffset>> set,
    ICommandHandler<ProveSession, Result> prove,
    ICurrentPrincipal caller
) : ICommandHandler<ChangePassword, Result>
{
    public async ValueTask<Result> Handle(ChangePassword command, CancellationToken cancellationToken)
    {
        if (await once.IsLeakedAsync(leaked, command.Password, cancellationToken))
            return NewPassword.Leaked;

        // Made once: with the same hash, a second run knows the password it finds is the one it set.
        var hash = await once.RunAsync(
            nameof(PasswordHash),
            async token => await hasher.HashAsync(command.Password, token),
            cancellationToken
        );
        return await unitOfWork.RunAsync(
            async token =>
            {
                var changed = await set.Handle(new(caller.Subject(), caller.Session(), hash), token);
                return changed.IsFailure
                    ? changed.Error
                    : await prove.Handle(new(caller.Subject(), caller.Session(), changed.Value), token);
            },
            writesInbox: false,
            cancellationToken
        );
    }
}
