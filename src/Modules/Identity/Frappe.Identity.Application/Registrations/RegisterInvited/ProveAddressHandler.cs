using Frappe.Identity.Application.Legal;
using Frappe.Identity.Application.People;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

internal sealed class ProveAddressHandler(
    IEnumerable<IAddressProof> proofs,
    IPeopleQueryService people,
    ICurrentLegalDocuments documents,
    TimeProvider time
) : IQueryHandler<ProveAddress, Result<ProvenEmail>>
{
    public async ValueTask<Result<ProvenEmail>> Handle(ProveAddress query, CancellationToken cancellationToken)
    {
        // The link first: whoever has none learns nothing else.
        if (await FindAsync(query.Token, cancellationToken) is not { } proven)
            return RegistrationErrors.LinkNotFound;

        switch (await people.FindUseAsync(proven, cancellationToken))
        {
            case AddressUse.HasAccount:
                return RegistrationErrors.AccountExists;
            // It made an account that has another address now. The one it was sent to is free, and it stays so.
            case AddressUse.LinkUsed:
                return RegistrationErrors.LinkNotFound;
            default:
                return await documents.AreInForceAsync(query.Terms, query.Privacy, time.GetUtcNow(), cancellationToken)
                    ? proven
                    : LegalErrors.Outdated;
        }
    }

    private async ValueTask<ProvenEmail?> FindAsync(AddressToken token, CancellationToken cancellationToken)
    {
        foreach (var proof in proofs)
        {
            if (await proof.FindAddressAsync(token.Value, cancellationToken) is { } proven)
            {
                return Email.Create(proven.Address) is { IsSuccess: true } email
                    ? new(new(proven.LinkId), email.Value)
                    : null;
            }
        }

        return null;
    }
}
