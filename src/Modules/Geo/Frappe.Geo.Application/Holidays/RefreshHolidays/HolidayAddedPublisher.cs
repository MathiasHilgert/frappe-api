using Frappe.Geo.Contracts.Events;
using Frappe.Geo.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

internal sealed class HolidayAddedPublisher : IPublisher<HolidayAdded, HolidayAddedV1>
{
    public HolidayAddedV1 Map(HolidayAdded domainEvent) =>
        new(
            domainEvent.Key,
            domainEvent.Country.Value,
            domainEvent.Division?.Value,
            domainEvent.Date,
            domainEvent.Category,
            domainEvent.IsOfficial
        );
}
