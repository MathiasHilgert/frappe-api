using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class ResetPasswordHandler(
    ISubjectRepository subjects,
    ISessionRepository sessions,
    IEmailChangeRepository changes,
    TimeProvider time
) : ICommandHandler<ResetPassword, Result<SessionHolder>>
{
    public async ValueTask<Result<SessionHolder>> Handle(ResetPassword command, CancellationToken cancellationToken)
    {
        // An address with no account was sent no code: whoever got here guessed it, and learns nothing.
        if (await subjects.FindHeldByEmailAsync(command.Address, cancellationToken) is not { } subject)
            return CodeErrors.Rejected;

        subject.ResetPassword(command.Hash, time.GetKeptNow());
        await sessions.RemoveAllAsync(subject.Id, cancellationToken);
        await changes.RemovePendingAsync(subject.Id, cancellationToken);
        return SessionHolder.Of(subject);
    }
}
