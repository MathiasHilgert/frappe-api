using Frappe.Geo.Contracts.Events;
using Frappe.Geo.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

internal sealed class HolidayMovedPublisher : IPublisher<HolidayMoved, HolidayMovedV1>
{
    public HolidayMovedV1 Map(HolidayMoved domainEvent) =>
        new(
            domainEvent.Key,
            domainEvent.Country.Value,
            domainEvent.Division?.Value,
            domainEvent.Date,
            domainEvent.PreviousDate,
            domainEvent.Category,
            domainEvent.IsOfficial
        );
}
