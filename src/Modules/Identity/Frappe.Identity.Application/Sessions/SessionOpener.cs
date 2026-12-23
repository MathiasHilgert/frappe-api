using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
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
    IAuditNote audit,
    TimeProvider time
)
{
    /// <param name="earn">What gives whoever asks a session, and says whose it is.</param>
    /// <param name="method">How they proved who they are.</param>
    /// <param name="device">What they are on.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <summary>Runs what earns the session, and opens it.</summary>
    public async ValueTask<Result<SessionResponse>> OpenAsync(
        Func<CancellationToken, ValueTask<Result<SessionHolder>>> earn,
        SignInMethod method,
        DeviceName? device,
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

                // What earns it holds the person, and the clock is read after: whatever ends the sessions next finds
                // this one. What ended those of before may have done it by a clock ahead of this one: the session is
                // not older than that either, or nobody could use it.
                var holder = await earn(inner);
                if (holder.IsFailure)
                    return holder.Error;

                audit.ProvedToBe(holder.Value.Person);
                var now = time.GetUtcNow();
                if (now < holder.Value.SessionsValidFrom)
                    now = holder.Value.SessionsValidFrom;

                var session = Session.Open(id, holder.Value.Id, method, token, device, now);
                sessions.Add(session);
                return SessionResponse.Of(session, token);
            },
            writesInbox: false,
            cancellationToken
        );
    }
}
