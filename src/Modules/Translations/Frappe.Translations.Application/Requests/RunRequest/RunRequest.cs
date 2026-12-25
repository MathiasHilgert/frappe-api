using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Translations.Domain.Requests;

namespace Frappe.Translations.Application.Requests.RunRequest;

/// <summary>Translates what waits of a request, if it is still the one that was asked.</summary>
[System]
internal sealed record RunRequest(TranslationRequestId RequestId, RequestRevision Revision) : ICommand<Result>;
