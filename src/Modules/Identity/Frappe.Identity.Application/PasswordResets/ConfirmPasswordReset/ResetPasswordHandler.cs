using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class ResetPasswordHandler(
    IPasswordResetRepository resets,
    ISubjectRepository subjects,
    TimeProvider time
) : ICommandHandler<ResetPassword, Result<SubjectId>>
{
    public async ValueTask<Result<SubjectId>> Handle(ResetPassword command, CancellationToken cancellationToken)
    {
        if (await resets.GetAsync(command.PasswordResetId, cancellationToken) is not { Email: { } email } reset)
            return PasswordResetErrors.NotFound;

        // An address with no account was sent no code: whoever got here guessed it, and learns nothing.
        if (await subjects.FindHeldByEmailAsync(email, cancellationToken) is not { } subject)
            return CodeErrors.Rejected;

        var changed = subject.ResetPassword(reset, command.Hash, time.GetUtcNow());
        return changed.IsFailure ? changed.Error : subject.Id;
    }
}
