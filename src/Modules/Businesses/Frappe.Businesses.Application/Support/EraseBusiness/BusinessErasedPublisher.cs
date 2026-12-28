using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.EraseBusiness;

internal sealed class BusinessErasedPublisher : IPublisher<BusinessErased, BusinessErasedV1>
{
    public BusinessErasedV1 Map(BusinessErased domainEvent) => new(domainEvent.BusinessId.Value, domainEvent.ErasedAt);
}
