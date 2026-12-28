using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

/// <summary>A text as it is stored: none when the business has not written it.</summary>
internal sealed record StoredText(TranslatedText? Text, long Version);
