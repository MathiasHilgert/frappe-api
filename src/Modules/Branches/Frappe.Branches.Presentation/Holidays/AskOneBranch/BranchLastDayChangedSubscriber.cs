using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Holidays.AskOneBranch.AskOneBranch;

namespace Frappe.Branches.Presentation.Holidays.AskOneBranch;

/// <summary>A branch that goes on opens on holidays that its last day left out.</summary>
internal sealed class BranchLastDayChangedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<BranchLastDayChangedV1>
{
    public ValueTask<Result> Handle(
        IncomingMessage<BranchLastDayChangedV1> incoming,
        CancellationToken cancellationToken
    ) => handler.Handle(new(new BranchId(incoming.Payload.BranchId)), cancellationToken);
}
