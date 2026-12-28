using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.FollowBusiness.FollowBusiness;

namespace Frappe.Media.Presentation.Galleries.FollowBusiness;

internal sealed class BusinessReopenedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<BusinessReopenedV1>
{
    public ValueTask<Result> Handle(
        IncomingMessage<BusinessReopenedV1> incoming,
        CancellationToken cancellationToken
    ) => handler.FollowAsync(BusinessChange.Reopened, incoming, cancellationToken);
}
