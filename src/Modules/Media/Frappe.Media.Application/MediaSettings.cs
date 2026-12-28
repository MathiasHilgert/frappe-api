namespace Frappe.Media.Application;

/// <summary>What the module is configured with, as its use cases need it.</summary>
/// <param name="MostBytes">The biggest file somebody may upload.</param>
internal sealed record MediaSettings(long MostBytes);
