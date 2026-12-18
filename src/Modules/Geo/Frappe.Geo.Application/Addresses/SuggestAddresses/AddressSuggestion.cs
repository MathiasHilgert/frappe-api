namespace Frappe.Geo.Application.Addresses.SuggestAddresses;

/// <summary>An address someone may mean.</summary>
/// <param name="Id">What to send back to get its address. It is opaque, and good for a short while.</param>
/// <param name="Text">The whole suggestion, as shown.</param>
/// <param name="MainText">Its first line: the street and number.</param>
/// <param name="SecondaryText">Its second line: the place.</param>
internal sealed record AddressSuggestion(string Id, string Text, string? MainText, string? SecondaryText);
