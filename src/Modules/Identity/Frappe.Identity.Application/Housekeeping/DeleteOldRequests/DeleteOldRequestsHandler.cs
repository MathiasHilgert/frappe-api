using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Housekeeping.DeleteOldRequests;

internal sealed class DeleteOldRequestsHandler(IOldRequests old) : ICommandHandler<DeleteOldRequests, Result>
{
    /// <summary>A code lasts minutes. A day later whoever asked for one has asked for another.</summary>
    private static readonly TimeSpan OfARequest = TimeSpan.FromDays(1);

    /// <summary>An ended session is kept a month, to answer a person who asks who was in their account.</summary>
    private static readonly TimeSpan OfAnEndedSession = TimeSpan.FromDays(30);

    public async ValueTask<Result> Handle(DeleteOldRequests command, CancellationToken cancellationToken)
    {
        await old.DeleteRequestsAsync(command.AsOf - OfARequest, cancellationToken);
        await old.DeleteEmailChangesAsync(command.AsOf - EmailChange.GiveBackPeriod, cancellationToken);
        await old.DeleteSessionsAsync(command.AsOf - OfAnEndedSession, cancellationToken);
        return Result.Success;
    }
}
