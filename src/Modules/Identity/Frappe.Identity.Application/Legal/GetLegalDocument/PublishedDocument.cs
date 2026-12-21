using Frappe.Platform.Domain;

namespace Frappe.Identity.Application.Legal.GetLegalDocument;

/// <summary>A version that is published, with its text in every language.</summary>
internal sealed record PublishedDocument(string Version, DateTimeOffset PublishedAt, LocalizedText Text);
