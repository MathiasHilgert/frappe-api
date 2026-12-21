using System.Text.Json.Serialization;

namespace Frappe.Geo.Presentation.Addresses.SuggestAddresses;

/// <summary>What someone is typing, to get suggestions for.</summary>
/// <param name="Text">What was typed so far.</param>
/// <param name="Session">A value the client makes up per form and sends with each of its requests for suggestions.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record SuggestAddressesRequest(string Text, string? Session = null);
