using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.ReinstateBusiness;

internal sealed class BusinessReinstatedPublisher : IPublisher<BusinessReinstated, BusinessReinstatedV1>
{
    public BusinessReinstatedV1 Map(BusinessReinstated domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.ReinstatedAt);
}
