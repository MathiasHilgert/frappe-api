namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A category of a holidays file.</summary>
internal sealed record HolidayCategoryFile(bool DayOff, Dictionary<string, string> Name, bool Commercial = false);
