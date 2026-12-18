namespace Frappe.Geo.Domain.Holidays;

/// <summary>One line of the file the government publishes.</summary>
/// <param name="Date">The day it is kept.</param>
/// <param name="Name">Its name, in the language of the file.</param>
/// <param name="Category">The category the type of the line stands for.</param>
internal sealed record OfficialEntry(DateOnly Date, string Name, string Category);
