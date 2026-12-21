namespace Frappe.Geo.Application.Addresses.SuggestAddresses;

/// <summary>The suggestions for a text. With none, it may say why: the address can still be typed by hand.</summary>
/// <param name="Suggestions">The suggestions, the likeliest first.</param>
/// <param name="Reason">Why there are none, when it is not that nothing matches.</param>
/// <param name="Attribution">The credit the provider's terms ask to show next to them, if any.</param>
internal sealed record AddressSuggestions(
    IReadOnlyList<AddressSuggestion> Suggestions,
    AddressGap? Reason,
    string? Attribution
);
