using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>Somebody accepted a version of a document.</summary>
[Metric("identity.legal_document.accepted", Labels = [nameof(Kind)])]
internal sealed record LegalDocumentAccepted(
    SubjectId SubjectId,
    LegalDocumentKind Kind,
    DocumentVersion Version,
    DateTimeOffset At
) : IDomainEvent;
