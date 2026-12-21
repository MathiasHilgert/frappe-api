using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.AcceptLegalDocument;

internal sealed class AcceptLegalDocumentHandler(
    ISubjectRepository subjects,
    ICurrentLegalDocuments documents,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<AcceptLegalDocument, Result>
{
    public async ValueTask<Result> Handle(AcceptLegalDocument command, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var current = await documents.ListAsync(now, cancellationToken);
        if (!current.Any(document => document.Kind == command.Kind && document.Version == command.Version))
            return LegalErrors.Outdated;

        if (await subjects.GetAsync(caller.Subject(), cancellationToken) is not { } subject)
            return AccountErrors.NotFound;

        subject.Accept(command.Kind, command.Version, now);
        return Result.Success;
    }
}
