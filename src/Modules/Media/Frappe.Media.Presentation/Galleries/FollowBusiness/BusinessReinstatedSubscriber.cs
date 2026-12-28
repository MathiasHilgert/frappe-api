using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.FollowBusiness.FollowBusiness;

namespace Frappe.Media.Presentation.Galleries.FollowBusiness;

internal sealed class BusinessReinstatedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<BusinessReinstatedV1>
{
    public ValueTask<Result> Handle(
        IncomingMessage<BusinessReinstatedV1> incoming,
        CancellationToken cancellationToken
    ) => handler.FollowAsync(BusinessChange.Reinstated, incoming, cancellationToken);
}
