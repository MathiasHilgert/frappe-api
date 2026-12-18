using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.Application.Ports;

/// <summary>The reviewed holiday files: one book per country that has one.</summary>
internal interface IHolidayBooks
{
    Task<IReadOnlyList<HolidayBook>> ReadAsync(CancellationToken cancellationToken);
}
