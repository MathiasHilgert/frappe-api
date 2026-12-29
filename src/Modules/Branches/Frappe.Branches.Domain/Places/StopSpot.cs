namespace Frappe.Branches.Domain.Places;

/// <summary>Where a stop is, and whether others are told.</summary>
/// <param name="Locality">Its city.</param>
/// <param name="Place">Its place in it.</param>
/// <param name="IsPublic">Whether others see the place. When they do not, they see its hours and its city.</param>
internal sealed record StopSpot(LocalityCode Locality, StopPlace Place, bool IsPublic);
