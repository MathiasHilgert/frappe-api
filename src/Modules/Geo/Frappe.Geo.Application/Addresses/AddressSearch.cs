using Frappe.Geo.Domain.Countries;

namespace Frappe.Geo.Application.Addresses;

/// <summary>What a provider is asked. None of it is kept or logged.</summary>
/// <param name="Country">The country the address is in.</param>
/// <param name="Text">What was typed, or the suggestion that was chosen.</param>
/// <param name="Session">What groups the suggestions one form asks for, when the client sends it.</param>
/// <param name="Language">The language of the request, without its region.</param>
internal sealed record AddressSearch(CountryCode Country, string Text, string? Session, string Language);
