using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Closing.CloseBusiness;

internal sealed class BusinessClosedPublisher : IPublisher<BusinessClosed, BusinessClosedV1>
{
    public BusinessClosedV1 Map(BusinessClosed domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.ClosedAt, domainEvent.ClosesOn);
}
