using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.CloseSession;

internal sealed class CloseSessionHandler(ISessionRepository sessions, ICurrentPrincipal caller)
    : ICommandHandler<CloseSession, Result>
{
    public async ValueTask<Result> Handle(CloseSession command, CancellationToken cancellationToken)
    {
        // Somebody else's session is not found, as one that does not exist.
        var id = command.SessionId ?? caller.Session();
        return await sessions.RemoveAsync(caller.Subject(), id, cancellationToken)
            ? Result.Success
            : SessionErrors.NotFound;
    }
}
