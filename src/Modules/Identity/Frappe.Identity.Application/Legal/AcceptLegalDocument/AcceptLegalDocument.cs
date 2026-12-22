using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.AcceptLegalDocument;

/// <summary>Whoever is signed in accepts the version in force of a document.</summary>
[Self]
internal sealed record AcceptLegalDocument(LegalDocumentKind Kind, DocumentVersion Version) : ICommand<Result>;
