using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.SignInWithPassword;

internal sealed class KeepPasswordHandler(ISubjectRepository subjects)
    : ICommandHandler<KeepPassword, Result<SubjectId>>
{
    public async ValueTask<Result<SubjectId>> Handle(KeepPassword command, CancellationToken cancellationToken)
    {
        // Held, so a change that is about to commit is waited for, and one that comes later finds this session.
        var subject = await subjects.GetHeldAsync(command.SubjectId, cancellationToken);
        if (subject is null || !subject.StillHasPasswordOf(command.ChangedAt))
            return SessionErrors.Rejected;

        if (command.Renewed is { } renewed)
            subject.Password!.Renew(renewed);

        return subject.Id;
    }
}
