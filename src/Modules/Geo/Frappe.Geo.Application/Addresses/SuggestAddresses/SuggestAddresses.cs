using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Addresses.SuggestAddresses;

/// <summary>
/// Suggests addresses for a text someone is typing, in the language of the request. Anyone may ask, within a limit
/// per origin and a cap per day for the whole platform. The text is sent to the provider and kept nowhere.
/// </summary>
/// <param name="Country">The country the address is in.</param>
/// <param name="Text">What was typed so far.</param>
/// <param name="Session">The session of the form, when the client sends one.</param>
[Public]
internal sealed record SuggestAddresses(CountryCode Country, AddressText Text, AddressSession? Session)
    : ICommand<Result<AddressSuggestions>>;
