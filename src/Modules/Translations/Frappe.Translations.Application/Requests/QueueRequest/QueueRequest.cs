using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Requests.QueueRequest;

/// <summary>Keeps texts to translate them later, in place of what waited of the same subject.</summary>
/// <param name="Subject">Which text it is.</param>
/// <param name="AskedAs">What whoever asks calls the request.</param>
/// <param name="Revision">Which change of the text it is.</param>
/// <param name="Batch">The texts.</param>
/// <param name="Languages">To which languages; every one there is when it is <see langword="null"/>.</param>
[System]
internal sealed record QueueRequest(
    RequestSubject Subject,
    AskedId AskedAs,
    RequestRevision Revision,
    TextBatch Batch,
    IReadOnlyList<Locale>? Languages
) : ICommand<Result>;
