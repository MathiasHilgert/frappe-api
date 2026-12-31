using Frappe.Businesses.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Attention.LookAtBranches.LookAtBranches;

namespace Frappe.Branches.Presentation.Attention.LookAtBranches;

/// <summary>A business that takes away its telephone may leave branches that inherit it with none.</summary>
internal sealed class ProfileChangedSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<ProfileChangedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<ProfileChangedV1> incoming,
        CancellationToken cancellationToken
    ) => await handler.Handle(new Command(), cancellationToken);
}
