using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.FollowBusiness.FollowBusiness;

namespace Frappe.Media.Presentation.Galleries.FollowBusiness;

internal sealed class BusinessClosedSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<BusinessClosedV1>
{
    public ValueTask<Result> Handle(IncomingMessage<BusinessClosedV1> incoming, CancellationToken cancellationToken) =>
        handler.FollowAsync(BusinessChange.Closed, incoming, cancellationToken);
}
