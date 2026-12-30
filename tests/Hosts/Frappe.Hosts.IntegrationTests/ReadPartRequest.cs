using System.Text.Json.Serialization;

namespace Frappe.Hosts.IntegrationTests;

internal sealed record ReadPartRequest([property: JsonRequired] int Quantity, string? Note = null);
