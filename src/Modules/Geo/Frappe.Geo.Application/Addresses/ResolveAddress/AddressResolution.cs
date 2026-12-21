namespace Frappe.Geo.Application.Addresses.ResolveAddress;

/// <summary>The address of a suggestion. With none, it says why: the address can still be typed by hand.</summary>
/// <param name="Address">The address.</param>
/// <param name="Reason">Why there is none.</param>
/// <param name="Attribution">The credit the provider's terms ask to show next to it, if any.</param>
internal sealed record AddressResolution(ResolvedAddress? Address, AddressGap? Reason, string? Attribution);
