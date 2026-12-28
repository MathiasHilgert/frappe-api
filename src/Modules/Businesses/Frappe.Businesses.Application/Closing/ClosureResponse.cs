namespace Frappe.Businesses.Application.Closing;

/// <summary>A business that was closed.</summary>
/// <param name="ClosesOn">Until when it may be opened again.</param>
internal sealed record ClosureResponse(DateTimeOffset ClosesOn);
