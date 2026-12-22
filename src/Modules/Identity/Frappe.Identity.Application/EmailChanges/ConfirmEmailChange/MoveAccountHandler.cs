using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class MoveAccountHandler(ISubjectRepository subjects, ISessionRepository sessions, TimeProvider time)
    : ICommandHandler<MoveAccount, Result<MovedAccount>>
{
    public async ValueTask<Result<MovedAccount>> Handle(MoveAccount command, CancellationToken cancellationToken)
    {
        // Held, so of two changes at once the second one keeps the address the first one left.
        var subject = await subjects.GetHeldAsync(command.SubjectId, cancellationToken);
        if (subject is not { Account.Email: { } previous })
            return AccountErrors.NotFound;

        // Its owner may have recovered the account since this request began: a session that ended moves nothing.
        var session = await sessions.GetAsync(command.SessionId, cancellationToken);
        if (session is null || !session.IsStillOf(subject))
            return SessionErrors.NotFound;

        var now = time.GetKeptNow();
        subject.MoveTo(command.Email, now);
        return new MovedAccount(previous, now);
    }
}
