using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class MoveAccountHandler(ISubjectRepository subjects, ISessionRepository sessions)
    : ICommandHandler<MoveAccount, Result<Email>>
{
    public async ValueTask<Result<Email>> Handle(MoveAccount command, CancellationToken cancellationToken)
    {
        // Held, so of two changes at once the second one keeps the address the first one left.
        var subject = await subjects.GetHeldAsync(command.SubjectId, cancellationToken);
        if (subject is not { Account: { Email: { } previous } account })
            return AccountErrors.NotFound;

        // Its owner may have recovered the account since this request began: a session that ended moves nothing.
        var session = await sessions.GetAsync(command.SessionId, cancellationToken);
        if (session is null || !session.IsStillOf(subject))
            return SessionErrors.NotFound;

        // Asked for before every session ended: by whoever was in the account then, and not by its owner. Its mail is
        // still a genuine one, and the owner may press its button.
        if (command.RequestedAt < subject.SessionsValidFrom)
            return CodeErrors.Rejected;

        account.MoveTo(command.Email);
        return previous;
    }
}
