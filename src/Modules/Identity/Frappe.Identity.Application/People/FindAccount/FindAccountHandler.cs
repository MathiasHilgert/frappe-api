using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.FindAccount;

internal sealed class FindAccountHandler(IPeopleQueryService people) : IQueryHandler<FindAccount, Result<bool>>
{
    public async ValueTask<Result<bool>> Handle(FindAccount query, CancellationToken cancellationToken) =>
        await people.HasAccountAsync(query.Email, cancellationToken);
}
