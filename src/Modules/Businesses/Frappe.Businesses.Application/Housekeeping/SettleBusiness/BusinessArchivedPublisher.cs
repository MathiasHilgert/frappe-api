using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Housekeeping.SettleBusiness;

internal sealed class BusinessArchivedPublisher : IPublisher<BusinessArchived, BusinessArchivedV1>
{
    public BusinessArchivedV1 Map(BusinessArchived domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.ArchivedAt);
}
