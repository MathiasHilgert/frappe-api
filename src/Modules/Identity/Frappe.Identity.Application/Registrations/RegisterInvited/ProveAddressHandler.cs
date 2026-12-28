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
) : IQueryHandler<ProveAddress, Result<Email>>
{
    public async ValueTask<Result<Email>> Handle(ProveAddress query, CancellationToken cancellationToken)
    {
        // The link first: whoever has none learns nothing else.
        if (await FindAsync(query.Token, cancellationToken) is not { } address)
            return RegistrationErrors.LinkNotFound;

        if (await people.HasAccountAsync(address, cancellationToken))
            return RegistrationErrors.AccountExists;

        return await documents.AreInForceAsync(query.Terms, query.Privacy, time.GetUtcNow(), cancellationToken)
            ? address
            : LegalErrors.Outdated;
    }

    private async ValueTask<Email?> FindAsync(AddressToken token, CancellationToken cancellationToken)
    {
        foreach (var proof in proofs)
        {
            if (await proof.FindAddressAsync(token.Value, cancellationToken) is { } address)
                return Email.Create(address) is { IsSuccess: true } email ? email.Value : null;
        }

        return null;
    }
}
