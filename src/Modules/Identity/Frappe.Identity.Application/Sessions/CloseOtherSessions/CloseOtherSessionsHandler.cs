using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.CloseOtherSessions;

internal sealed class CloseOtherSessionsHandler(ISessionRepository sessions, ICurrentPrincipal caller)
    : ICommandHandler<CloseOtherSessions, Result>
{
    public async ValueTask<Result> Handle(CloseOtherSessions command, CancellationToken cancellationToken)
    {
        await sessions.RemoveOthersAsync(caller.Subject(), caller.Session(), cancellationToken);
        return Result.Success;
    }
}
