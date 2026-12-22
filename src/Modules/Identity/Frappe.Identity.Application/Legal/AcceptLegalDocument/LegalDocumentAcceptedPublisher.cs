using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Legal.AcceptLegalDocument;

internal sealed class LegalDocumentAcceptedPublisher : IPublisher<LegalDocumentAccepted, LegalDocumentAcceptedV1>
{
    public LegalDocumentAcceptedV1 Map(LegalDocumentAccepted domainEvent) =>
        new(
            domainEvent.SubjectId.Value,
            LegalDocumentNames.Of(domainEvent.Kind),
            domainEvent.Version.Value,
            domainEvent.At
        );
}
