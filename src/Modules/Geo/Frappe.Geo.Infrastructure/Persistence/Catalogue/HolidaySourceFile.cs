namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>Where a holiday of a division is written: the law, decree or ordinance, and where to read it.</summary>
internal sealed record HolidaySourceFile(string Law, string Url);
