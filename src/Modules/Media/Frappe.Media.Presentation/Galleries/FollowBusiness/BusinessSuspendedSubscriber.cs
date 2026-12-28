using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.FollowBusiness.FollowBusiness;

namespace Frappe.Media.Presentation.Galleries.FollowBusiness;

internal sealed class BusinessSuspendedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<BusinessSuspendedV1>
{
    public ValueTask<Result> Handle(
        IncomingMessage<BusinessSuspendedV1> incoming,
        CancellationToken cancellationToken
    ) => handler.FollowAsync(BusinessChange.Suspended, incoming, cancellationToken);
}
