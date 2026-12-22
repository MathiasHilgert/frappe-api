using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

internal sealed class SetPasswordHandler(
    ISubjectRepository subjects,
    ISessionRepository sessions,
    IEmailChangeRepository changes,
    TimeProvider time
) : ICommandHandler<SetPassword, Result<DateTimeOffset>>
{
    public async ValueTask<Result<DateTimeOffset>> Handle(SetPassword command, CancellationToken cancellationToken)
    {
        var subject = await subjects.GetHeldAsync(command.SubjectId, cancellationToken);
        var session = await sessions.GetAsync(command.SessionId, cancellationToken);
        if (subject is null || session is null)
            return SessionErrors.NotFound;

        // The commit landed and its answer was lost: the password is this one, from that moment.
        if (subject.Password is { } current && current.Hash == command.Hash)
            return current.ChangedAt;

        // The request took a while. When its owner recovered the account meanwhile, this session is one of those that
        // ended, and proving it now would bring it back.
        if (!session.IsStillOf(subject))
            return SessionErrors.NotFound;

        // The moment is taken once nobody else is opening a session: one opened before it, with the password that goes
        // away, is older than it. It is one the database keeps: a finer one told to other modules would be later than the
        // session that goes on.
        var now = time.GetKeptNow();
        subject.ChangePassword(command.Hash, now);

        // Moments tell them apart too, as long as every replica has the same time. This does not need that.
        await sessions.RemoveOthersAsync(subject.Id, session.Id, cancellationToken);
        await changes.RemovePendingAsync(subject.Id, cancellationToken);
        return now;
    }
}
