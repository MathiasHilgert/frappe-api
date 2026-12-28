using Frappe.Identity.Application.People.FindAccount;
using Frappe.Identity.Application.People.ListPeople;
using Frappe.Identity.Application.People.ListTakeovers;
using Frappe.Identity.Contracts;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Presentation;

/// <summary>The answers of the module's own queries, as plain values.</summary>
internal sealed class IdentityFacade(
    IQueryHandler<ListPeople, Result<KnownPeople>> people,
    IQueryHandler<FindAccount, Result<KnownAddress>> accounts,
    IQueryHandler<ListTakeovers, Result<Takeovers>> takeovers
) : IIdentityFacade
{
    public async ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
        IReadOnlyList<Guid> personIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(personIds);
        var known = await people.Handle(
            new([.. personIds.Distinct().Select(id => new SubjectId(id))]),
            cancellationToken
        );
        return known.IsSuccess ? Result.Of(known.Value.People) : known.Error;
    }

    public async ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken)
    {
        var known = await FindAsync(email, cancellationToken);
        return known.IsSuccess ? known.Value.Language is not null : known.Error;
    }

    public async ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken)
    {
        var known = await FindAsync(email, cancellationToken);
        return known.IsSuccess ? Result.Of(known.Value.Language?.Value) : known.Error;
    }

    public async ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
        Guid personId,
        CancellationToken cancellationToken
    )
    {
        var found = await takeovers.Handle(new(new SubjectId(personId)), cancellationToken);
        return found.IsSuccess ? Result.Of(found.Value.Times) : found.Error;
    }

    private async ValueTask<Result<KnownAddress>> FindAsync(string email, CancellationToken cancellationToken)
    {
        var address = Email.Create(email);
        return address.IsSuccess ? await accounts.Handle(new(address.Value), cancellationToken) : address.Error;
    }
}
