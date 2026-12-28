namespace Frappe.Businesses.Infrastructure.Persistence.Types;

/// <summary>A type as <c>business-types.json</c> writes it, with its texts by language.</summary>
internal sealed record ListedType(
    string Code,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string> Description
);
