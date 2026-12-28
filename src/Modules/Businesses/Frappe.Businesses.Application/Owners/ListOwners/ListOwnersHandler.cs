using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.ListOwners;

internal sealed class ListOwnersHandler(
    IListOwnersQueryService owners,
    IIdentityFacade identity,
    ICurrentPrincipal caller
) : IQueryHandler<ListOwners, Result<BusinessOwners>>
{
    public async ValueTask<Result<BusinessOwners>> Handle(ListOwners query, CancellationToken cancellationToken)
    {
        var stored = await owners.ListAsync(caller.Business(), cancellationToken);
        var people = await identity.ListPeopleAsync(
            [.. stored.Select(owner => owner.PersonId.Value)],
            cancellationToken
        );
        if (people.IsFailure)
            return people.Error;

        // Somebody who cannot be read is still an owner: they are shown without a name, and never left out.
        var known = people.Value.ToDictionary(person => person.Id);
        return new BusinessOwners([
            .. stored
                .OrderByDescending(owner => owner.Role)
                .ThenBy(owner => owner.Since)
                .Select(owner =>
                {
                    var person = known.GetValueOrDefault(owner.PersonId.Value);
                    return new BusinessOwner(
                        owner.PersonId.Value,
                        person?.GivenName,
                        person?.FamilyName,
                        person?.Email,
                        owner.Role,
                        owner.Since
                    );
                }),
        ]);
    }
}
