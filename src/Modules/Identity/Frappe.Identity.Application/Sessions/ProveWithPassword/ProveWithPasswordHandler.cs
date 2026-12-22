using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions.SignInWithPassword;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ProveWithPassword;

/// <summary>
/// The same check as signing in, with the same count of failures: a session left open is no way to try passwords.
/// </summary>
[ExternalEffect]
internal sealed class ProveWithPasswordHandler(
    ISignInFailures failures,
    IPasswordHasher hasher,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ISubjectRepository subjects,
    ICommandHandler<KeepPassword, Result<SessionHolder>> keep,
    ICommandHandler<ProveSession, Result> prove,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<ProveWithPassword, Result>
{
    public async ValueTask<Result> Handle(ProveWithPassword command, CancellationToken cancellationToken)
    {
        var readAt = time.GetUtcNow();
        var read = await unitOfWork.RunAsync(
            async token => Result.Of(await subjects.GetAsync(caller.Subject(), token)),
            writesInbox: false,
            cancellationToken
        );
        if (read.IsFailure)
            return read.Error;

        // Whoever signs in another way has no password to prove it with.
        if (read.Value is not { Password: { } password, Account.Email: { } email })
            return SessionErrors.Rejected;

        var refused = await once.RunAsync(
            nameof(ISignInFailures),
            async token => await failures.CountAsync(email, command.Origin, token),
            cancellationToken
        );
        if (refused is { } wait)
        {
            IdentityTelemetry.SignedIn(SignInMethod.Password, SignInOutcome.Limited);
            return SessionErrors.TooManyFailures(wait);
        }

        var proven = await ProveAsync(command, password, readAt, cancellationToken);
        if (proven.IsSuccess)
            await failures.ForgetAsync(email, command.Origin, cancellationToken);

        IdentityTelemetry.SignedIn(
            SignInMethod.Password,
            proven.IsSuccess ? SignInOutcome.Proven : SignInOutcome.Rejected
        );
        return proven;
    }

    private async ValueTask<Result> ProveAsync(
        ProveWithPassword command,
        Password password,
        DateTimeOffset readAt,
        CancellationToken cancellationToken
    )
    {
        var verdict = await hasher.VerifyAsync(password.Hash, command.Password, cancellationToken);
        if (!verdict.IsRight)
            return SessionErrors.Rejected;

        return await unitOfWork.RunAsync(
            async token =>
            {
                var kept = await keep.Handle(new(caller.Subject(), password.ChangedAt, verdict.Renewed), token);
                return kept.IsFailure
                    ? kept.Error
                    : await prove.Handle(new(caller.Subject(), caller.Session(), readAt), token);
            },
            writesInbox: false,
            cancellationToken
        );
    }
}
