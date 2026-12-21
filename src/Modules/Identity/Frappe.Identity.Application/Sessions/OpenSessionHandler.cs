using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions;

internal sealed class OpenSessionHandler(ISessionRepository sessions, TimeProvider time)
    : ICommandHandler<OpenSession, Result<SessionResponse>>
{
    public ValueTask<Result<SessionResponse>> Handle(OpenSession command, CancellationToken cancellationToken)
    {
        var token = SessionToken.New();
        var session = Session.Open(command.SubjectId, command.Method, token, command.Device, time.GetUtcNow());
        sessions.Add(session);
        return ValueTask.FromResult<Result<SessionResponse>>(
            new SessionResponse(session.Id.Value, token.Value, session.IdleExpiresAt, session.AbsoluteExpiresAt)
        );
    }
}
