using Frappe.Businesses.Application.Housekeeping.SettleBusiness;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Housekeeping.SettleBusiness.SettleBusiness;

namespace Frappe.Businesses.Presentation.Housekeeping.SettleBusiness;

/// <summary>A business that was erased meanwhile has nothing left to end.</summary>
[AlreadyHandled(BusinessErrors.NotFoundCode)]
internal sealed class SettleBusinessSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<BusinessIsDue>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<BusinessIsDue> incoming,
        CancellationToken cancellationToken
    ) => await handler.Handle(new(), cancellationToken);
}
