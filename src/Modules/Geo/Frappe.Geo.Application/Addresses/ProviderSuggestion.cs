namespace Frappe.Geo.Application.Addresses;

/// <summary>A suggestion as a provider gives it.</summary>
/// <param name="Reference">What the provider needs to turn it into an address later.</param>
/// <param name="Text">The whole suggestion, as shown.</param>
/// <param name="MainText">Its first line: the street and number.</param>
/// <param name="SecondaryText">Its second line: the place.</param>
internal sealed record ProviderSuggestion(string Reference, string Text, string? MainText, string? SecondaryText);
