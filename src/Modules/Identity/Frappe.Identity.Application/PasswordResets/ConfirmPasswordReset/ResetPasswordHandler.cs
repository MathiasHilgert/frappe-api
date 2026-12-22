using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class ResetPasswordHandler(
    ISubjectRepository subjects,
    IEmailChangeRepository changes,
    TimeProvider time
) : ICommandHandler<ResetPassword, Result<SubjectId>>
{
    public async ValueTask<Result<SubjectId>> Handle(ResetPassword command, CancellationToken cancellationToken)
    {
        // An address with no account was sent no code: whoever got here guessed it, and learns nothing.
        if (await subjects.FindHeldByEmailAsync(command.Address, cancellationToken) is not { } subject)
            return CodeErrors.Rejected;

        subject.ResetPassword(command.Hash, time.GetKeptNow());
        await changes.RemovePendingAsync(subject.Id, cancellationToken);
        return subject.Id;
    }
}
