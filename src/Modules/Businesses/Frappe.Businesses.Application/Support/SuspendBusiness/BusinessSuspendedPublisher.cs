using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.SuspendBusiness;

internal sealed class BusinessSuspendedPublisher : IPublisher<BusinessSuspended, BusinessSuspendedV1>
{
    public BusinessSuspendedV1 Map(BusinessSuspended domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.SuspendedAt);
}
