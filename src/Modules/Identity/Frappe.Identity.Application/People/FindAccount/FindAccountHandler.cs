using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.FindAccount;

internal sealed class FindAccountHandler(IPeopleQueryService people) : IQueryHandler<FindAccount, Result<KnownAddress>>
{
    public async ValueTask<Result<KnownAddress>> Handle(FindAccount query, CancellationToken cancellationToken) =>
        new KnownAddress(await people.FindLanguageAsync(query.Email, cancellationToken));
}
