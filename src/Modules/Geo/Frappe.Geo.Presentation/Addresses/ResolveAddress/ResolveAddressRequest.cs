using Frappe.Geo.Domain.Addresses;
using Frappe.Platform.Http;

namespace Frappe.Geo.Presentation.Addresses.ResolveAddress;

/// <summary>The suggestion someone chose, to get its address.</summary>
/// <param name="Suggestion">The id of the suggestion, as it was given.</param>
internal sealed record ResolveAddressRequest([property: MapsTo<SuggestionId>] string Suggestion);
