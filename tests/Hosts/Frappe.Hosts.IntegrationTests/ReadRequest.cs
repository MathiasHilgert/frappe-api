using System.Text.Json.Serialization;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A body with what a real one has: values that must come, one inside another, and a list.</summary>
internal sealed record ReadRequest(
    [property: JsonRequired] DayOfWeek Day,
    [property: JsonRequired] bool IsPublic,
    ReadPartRequest? Part = null,
    IReadOnlyList<ReadPartRequest>? Parts = null,
    IReadOnlyDictionary<string, string>? Names = null
);
