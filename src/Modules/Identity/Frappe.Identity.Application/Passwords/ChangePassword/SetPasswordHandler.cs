using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

internal sealed class SetPasswordHandler(ISubjectRepository subjects, TimeProvider time)
    : ICommandHandler<SetPassword, Result<DateTimeOffset>>
{
    public async ValueTask<Result<DateTimeOffset>> Handle(SetPassword command, CancellationToken cancellationToken)
    {
        if (await subjects.GetHeldAsync(command.SubjectId, cancellationToken) is not { } subject)
            return SubjectErrors.NotFound;

        // The moment is taken once nobody else is opening a session: one opened before it, with the password that goes
        // away, is older than it.
        var now = time.GetUtcNow();
        subject.ChangePassword(command.Hash, now);
        return now;
    }
}
