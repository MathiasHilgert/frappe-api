namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>When a rule falls: <c>fixed</c>, <c>nth-weekday</c>, <c>easter</c>, <c>hebrew</c> or <c>islamic</c>.</summary>
internal sealed record RuleDateFile(string Kind, int Month, int Day, int Week, string? Weekday, int Offset);
