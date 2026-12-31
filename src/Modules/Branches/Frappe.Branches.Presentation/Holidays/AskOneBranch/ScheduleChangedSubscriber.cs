using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Holidays.AskOneBranch.AskOneBranch;

namespace Frappe.Branches.Presentation.Holidays.AskOneBranch;

/// <summary>The day of a holiday may be left with nothing loaded, or a truck may go somewhere then.</summary>
[LatestStateOnly, AtOnce(4)]
internal sealed class ScheduleChangedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<ScheduleChangedV1>
{
    public ValueTask<Result> Handle(IncomingMessage<ScheduleChangedV1> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new BranchId(incoming.Payload.BranchId)), cancellationToken);
}
