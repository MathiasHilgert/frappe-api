using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions;

internal sealed class ProveSessionHandler(ISessionRepository sessions) : ICommandHandler<ProveSession, Result>
{
    public async ValueTask<Result> Handle(ProveSession command, CancellationToken cancellationToken)
    {
        if (await sessions.GetAsync(command.SubjectId, command.SessionId, cancellationToken) is not { } session)
            return SessionErrors.NotFound;

        session.Prove(command.At);
        return Result.Success;
    }
}
