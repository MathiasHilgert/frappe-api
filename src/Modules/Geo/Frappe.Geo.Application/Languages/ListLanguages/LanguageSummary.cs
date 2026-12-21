namespace Frappe.Geo.Application.Languages.ListLanguages;

/// <summary>A language content can be written in.</summary>
/// <param name="Tag">Its BCP-47 tag.</param>
/// <param name="Name">Its name in the language of the request.</param>
/// <param name="OwnName">What its speakers call it.</param>
/// <param name="Direction">The side it is written from.</param>
internal sealed record LanguageSummary(string Tag, string Name, string OwnName, WritingDirection Direction);
