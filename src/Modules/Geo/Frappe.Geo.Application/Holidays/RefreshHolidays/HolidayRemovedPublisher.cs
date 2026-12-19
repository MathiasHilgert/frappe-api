using Frappe.Geo.Contracts.Events;
using Frappe.Geo.Domain.Holidays.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

internal sealed class HolidayRemovedPublisher : IPublisher<HolidayRemoved, HolidayRemovedV1>
{
    public HolidayRemovedV1 Map(HolidayRemoved domainEvent) =>
        new(
            domainEvent.Key,
            domainEvent.Country.Value,
            domainEvent.Division?.Value,
            domainEvent.PreviousDate,
            domainEvent.Category,
            domainEvent.IsOfficial
        );
}
