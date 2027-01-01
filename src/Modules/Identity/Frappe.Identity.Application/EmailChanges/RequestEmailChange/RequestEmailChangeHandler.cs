using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.RequestEmailChange;

/// <summary>
/// It says nothing of an address another account has: whoever asked is told no more than that the code is on its way, and
/// what arrives is a notice for the owner of that address.
/// </summary>
internal sealed class RequestEmailChangeHandler(
    IEmailChangeRepository changes,
    ISubjectRepository subjects,
    ISessionRepository sessions,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<RequestEmailChange, Result<EmailChangeResponse>>
{
    public async ValueTask<Result<EmailChangeResponse>> Handle(
        RequestEmailChange command,
        CancellationToken cancellationToken
    )
    {
        // The commit may land and its answer be lost: the change is there, and running again must not make another.
        var id = await once.RunAsync(
            nameof(EmailChangeId),
            _ => ValueTask.FromResult(EmailChangeId.New()),
            cancellationToken
        );
        if (await changes.GetAsync(id, cancellationToken) is { } landed)
        {
            afterCommit.MeasureAsked(CodePurpose.EmailChange);
            return EmailChangeResponse.Of(landed);
        }

        // Held, so the sessions of the person do not end while this goes on: the changes there are go with them, and one
        // asked for by a session that ended would be made after that, and count.
        var subject = await subjects.GetHeldAsync(caller.Subject(), cancellationToken);
        if (subject is not { Account.Email: { } current })
            return AccountErrors.NotFound;

        var session = await sessions.GetAsync(caller.Session(), cancellationToken);
        if (session is null || !session.IsStillOf(subject))
            return SessionErrors.NotFound;

        if (current == command.Email)
            return EmailChangeErrors.Same;

        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(command.Email, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        var change = EmailChange.Request(id, subject.Id, command.Email, time.GetUtcNow());
        changes.Add(change);
        afterCommit.MeasureAsked(CodePurpose.EmailChange);
        return EmailChangeResponse.Of(change);
    }
}
