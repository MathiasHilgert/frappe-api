using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.GetLegalDocument;

/// <summary>A document to read before accepting it, so anyone reads it.</summary>
/// <param name="Kind">Which document.</param>
/// <param name="Version">Which version; <see langword="null"/> for the one in force.</param>
[Public]
internal sealed record GetLegalDocument(LegalDocumentKind Kind, DocumentVersion? Version = null)
    : IQuery<Result<LegalDocumentResponse>>;
