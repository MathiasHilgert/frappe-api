using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.ListTakeovers;

internal sealed class ListTakeoversHandler(IPeopleQueryService people) : IQueryHandler<ListTakeovers, Result<Takeovers>>
{
    public async ValueTask<Result<Takeovers>> Handle(ListTakeovers query, CancellationToken cancellationToken) =>
        new Takeovers(await people.ListTakeoversAsync(query.Person, cancellationToken));
}
