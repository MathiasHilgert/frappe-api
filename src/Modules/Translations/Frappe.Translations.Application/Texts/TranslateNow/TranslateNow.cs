using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts.TranslateNow;

/// <summary>Translates for somebody who is waiting. Nothing is kept: the module that asks has the text.</summary>
/// <param name="Asker">The module that asks.</param>
/// <param name="Batch">The texts.</param>
/// <param name="Languages">To which languages; every one there is when it is <see langword="null"/>.</param>
[System]
internal sealed record TranslateNow(Asker Asker, TextBatch Batch, IReadOnlyList<Locale>? Languages)
    : ICommand<Result<Translated>>;
