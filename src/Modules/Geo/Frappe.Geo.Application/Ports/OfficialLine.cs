namespace Frappe.Geo.Application.Ports;

/// <summary>One line of an official file. A date that could not be read is none.</summary>
/// <param name="Date">The day it is kept.</param>
/// <param name="Name">Its name.</param>
/// <param name="Type">The type the file gives it.</param>
internal sealed record OfficialLine(DateOnly? Date, string Name, string? Type);
