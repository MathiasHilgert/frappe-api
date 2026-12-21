using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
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
    ICommandHandler<KeepPassword, Result<SubjectId>> keep,
    SessionOpener sessions,
    TimeProvider time
) : ICommandHandler<SignInWithPassword, Result<SessionResponse>>
{
    public async ValueTask<Result<SessionResponse>> Handle(
        SignInWithPassword command,
        CancellationToken cancellationToken
    )
    {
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

        var opened = await OpenAsync(command, cancellationToken);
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
        CancellationToken cancellationToken
    )
    {
        var readAt = time.GetUtcNow();
        var read = await unitOfWork.RunAsync(
            async token => Result.Of(await subjects.FindPasswordAsync(command.Email, token)),
            writesInbox: false,
            cancellationToken
        );
        if (read.IsFailure)
            return read.Error;

        var verdict = await hasher.VerifyAsync(read.Value?.Hash, command.Password, cancellationToken);
        if (!verdict.IsRight || read.Value is not { } kept)
            return SessionErrors.Rejected;

        return await sessions.OpenAsync(
            token => keep.Handle(new(kept.SubjectId, kept.ChangedAt, verdict.Renewed), token),
            SignInMethod.Password,
            command.Device,
            readAt,
            cancellationToken
        );
    }
}
