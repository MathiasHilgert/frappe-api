using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

internal sealed class BusinessCreatedPublisher : IPublisher<BusinessCreated, BusinessCreatedV1>
{
    public BusinessCreatedV1 Map(BusinessCreated domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PrimaryOwnerId.Value, domainEvent.CreatedAt);
}
