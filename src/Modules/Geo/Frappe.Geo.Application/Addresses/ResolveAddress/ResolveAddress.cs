using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Addresses.ResolveAddress;

/// <summary>
/// Turns a suggestion someone chose into an address with its coordinates and, when exactly one matches, its locality
/// of the catalogue, in the language of the request. It is asked of the provider that gave the suggestion. Nothing
/// of it is kept.
/// </summary>
/// <param name="Country">The country the address is in.</param>
/// <param name="Suggestion">The suggestion, as its id says it.</param>
[Public]
internal sealed record ResolveAddress(CountryCode Country, SuggestionId Suggestion)
    : ICommand<Result<AddressResolution>>;
