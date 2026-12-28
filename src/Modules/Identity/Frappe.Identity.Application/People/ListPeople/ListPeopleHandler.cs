using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.ListPeople;

internal sealed class ListPeopleHandler(IPeopleQueryService people) : IQueryHandler<ListPeople, Result<KnownPeople>>
{
    public async ValueTask<Result<KnownPeople>> Handle(ListPeople query, CancellationToken cancellationToken)
    {
        if (query.People.Count > IIdentityFacade.MaxPeople)
            return PeopleErrors.TooMany;

        return query.People.Count == 0
            ? new KnownPeople([])
            : new KnownPeople(await people.ListAsync(query.People, cancellationToken));
    }
}
