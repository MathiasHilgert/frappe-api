using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions;

/// <summary>
/// Opens a session together with what earned it, in one unit of work: neither is there without the other. Every way to
/// sign in ends here.
/// </summary>
internal sealed class SessionOpener(
    ISessionRepository sessions,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    TimeProvider time
)
{
    /// <param name="earn">What gives whoever asks a session, and says whose it is.</param>
    /// <param name="method">How they proved who they are.</param>
    /// <param name="device">What they are on.</param>
    /// <param name="provenAt">
    /// When what they proved it with was read; <see langword="null"/> for now. A password that changes while it is
    /// being
    /// checked ends every session proven before, this one too.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <summary>Runs what earns the session, and opens it.</summary>
    public async ValueTask<Result<SessionResponse>> OpenAsync(
        Func<CancellationToken, ValueTask<Result<SubjectId>>> earn,
        SignInMethod method,
        DeviceName? device,
        DateTimeOffset? provenAt,
        CancellationToken cancellationToken
    )
    {
        // The commit may land and its answer be lost. The session is there then, and with it what earned it: running
        // again gives the same one, and not an error to somebody who did everything right.
        var (id, token) = await once.RunAsync(
            nameof(SessionOpener),
            _ => ValueTask.FromResult((SessionId.New(), SessionToken.New())),
            cancellationToken
        );
        return await unitOfWork.RunAsync<Result<SessionResponse>>(
            async inner =>
            {
                if (await sessions.GetAsync(id, inner) is { } landed)
                    return SessionResponse.Of(landed, token);

                var subject = await earn(inner);
                if (subject.IsFailure)
                    return subject.Error;

                var session = Session.Open(id, subject.Value, method, token, device, provenAt ?? time.GetUtcNow());
                sessions.Add(session);
                return SessionResponse.Of(session, token);
            },
            writesInbox: false,
            cancellationToken
        );
    }
}
