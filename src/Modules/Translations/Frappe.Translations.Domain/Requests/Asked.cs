using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Domain.Requests;

/// <summary>What another module asks for.</summary>
/// <param name="As">What it calls the request.</param>
/// <param name="Revision">Which change of the text it is.</param>
/// <param name="Batch">The texts.</param>
/// <param name="Languages">To which languages.</param>
internal sealed record Asked(AskedId As, RequestRevision Revision, TextBatch Batch, IReadOnlyList<Locale> Languages);
