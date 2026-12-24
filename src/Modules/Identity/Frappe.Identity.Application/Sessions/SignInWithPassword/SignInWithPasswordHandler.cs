using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.SignInWithPassword;

/// <summary>Checking a password takes its time on purpose, so it is done with no transaction open.</summary>
[ExternalEffect]
internal sealed class SignInWithPasswordHandler(
    ISignInFailures failures,
    IPasswordHasher hasher,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    ISubjectRepository subjects,
    ICommandHandler<KeepPassword, Result<SessionHolder>> keep,
    IAuditNote audit,
    SessionOpener sessions
) : ICommandHandler<SignInWithPassword, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        SignInWithPassword command,
        CancellationToken cancellationToken
    )
    {
        // Read before the failures are counted: whoever waits is told nothing of it, and the audit says which account they
        // were trying to enter.
        var read = await unitOfWork.RunAsync(
            async token => Result.Of(await subjects.FindPasswordAsync(command.Email, token)),
            writesInbox: false,
            cancellationToken
        );
        if (read.IsFailure)
            return read.Error;

        if (read.Value is { } known)
            audit.About<Subject>(known.SubjectId.Value.ToString("D"));

        var refused = await once.RunAsync(
            nameof(ISignInFailures),
            async token => await failures.CountAsync(command.Email, command.Origin, token),
            cancellationToken
        );
        if (refused is { } wait)
        {
            IdentityTelemetry.SignedIn(SignInMethod.Password, SignInOutcome.Limited);
            return SessionErrors.TooManyFailures(wait);
        }

        var opened = await OpenAsync(command, read.Value, cancellationToken);
        if (opened.IsSuccess)
            await failures.ForgetAsync(command.Email, command.Origin, cancellationToken);

        IdentityTelemetry.SignedIn(
            SignInMethod.Password,
            opened.IsSuccess ? SignInOutcome.Opened : SignInOutcome.Rejected
        );
        return opened;
    }

    private async ValueTask<Result<SessionResponse>> OpenAsync(
        SignInWithPassword command,
        KeptPassword? found,
        CancellationToken cancellationToken
    )
    {
        var verdict = await hasher.VerifyAsync(found?.Hash, command.Password, cancellationToken);
        if (!verdict.IsRight || found is not { ChangedAt: { } changedAt } kept)
            return SessionErrors.Rejected;

        return await sessions.OpenAsync(
            token => keep.Handle(new(kept.SubjectId, changedAt, verdict.Renewed), token),
            SignInMethod.Password,
            command.Device,
            cancellationToken
        );
    }
}
