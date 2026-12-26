using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>One call to a provider: texts of one context, from one language to another.</summary>
internal sealed record ProviderRequest(Locale From, Locale To, TextContext Context, IReadOnlyList<string> Texts);
