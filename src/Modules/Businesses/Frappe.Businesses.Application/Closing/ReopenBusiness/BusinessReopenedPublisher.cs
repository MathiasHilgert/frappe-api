using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Closing.ReopenBusiness;

internal sealed class BusinessReopenedPublisher : IPublisher<BusinessReopened, BusinessReopenedV1>
{
    public BusinessReopenedV1 Map(BusinessReopened domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.ReopenedAt);
}
