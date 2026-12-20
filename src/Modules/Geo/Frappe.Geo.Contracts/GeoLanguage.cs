namespace Frappe.Geo.Contracts;

/// <summary>A language content can be written in, as other modules see it.</summary>
/// <param name="Tag">Its BCP-47 tag.</param>
/// <param name="OwnName">What its speakers call it.</param>
/// <param name="Direction"><c>ltr</c> or <c>rtl</c>.</param>
public sealed record GeoLanguage(string Tag, string OwnName, string Direction);
