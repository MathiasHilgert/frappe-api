using Frappe.Businesses.Application.Businesses.GetBusinessFacts;
using Frappe.Businesses.Application.Logos.GetMailLogo;
using Frappe.Businesses.Application.Owners.ListOwnerIds;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Presentation;

/// <summary>The answers of the module's own queries, as plain values.</summary>
internal sealed class BusinessesFacade(
    IQueryHandler<GetBusinessFacts, Result<BusinessFacts>> facts,
    IQueryHandler<ListOwnerIds, Result<OwnerIds>> owners,
    IQueryHandler<GetMailLogo, Result<KeptMailLogo>> logos
) : IBusinessesFacade
{
    public ValueTask<Result<BusinessFacts>> GetAsync(CancellationToken cancellationToken) =>
        facts.Handle(new(), cancellationToken);

    public async ValueTask<Result<IReadOnlyList<Guid>>> ListOwnersAsync(CancellationToken cancellationToken)
    {
        var known = await owners.Handle(new(), cancellationToken);
        return known.IsSuccess
            ? Result.Of<IReadOnlyList<Guid>>([.. known.Value.People.Select(person => person.Value)])
            : known.Error;
    }

    public async ValueTask<Result<ReadOnlyMemory<byte>?>> GetMailLogoAsync(CancellationToken cancellationToken)
    {
        var kept = await logos.Handle(new(), cancellationToken);
        return kept.IsSuccess ? Result.Of<ReadOnlyMemory<byte>?>(kept.Value.Png?.AsMemory()) : kept.Error;
    }
}
