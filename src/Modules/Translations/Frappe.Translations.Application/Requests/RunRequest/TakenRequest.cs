using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Requests.RunRequest;

/// <summary>What this run translates.</summary>
internal sealed record TakenRequest(Asker Asker, TextBatch Batch, IReadOnlyList<Locale> Languages);
