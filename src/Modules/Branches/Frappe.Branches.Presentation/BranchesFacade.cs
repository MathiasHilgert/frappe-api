using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Branches.ListBranchSnapshots;
using Frappe.Branches.Application.Schedules.GetOpeningFacts;
using Frappe.Branches.Contracts;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation;

/// <summary>The answers of the module's own queries, as plain values.</summary>
internal sealed class BranchesFacade(
    IQueryHandler<ListBranchSnapshots, Result<BranchPage>> snapshots,
    IQueryHandler<GetOpeningFacts, Result<OpeningFacts>> openings
) : IBranchesFacade
{
    // In the words of the events, which are not the ones of the API.
    private static readonly Error UnknownService = Error.Validation(
        ServiceCode.UnknownCode,
        "A branch serves eat_in, pickup and delivery."
    );

    public async ValueTask<Result<BranchPage>> ListAsync(Guid? after, int limit, CancellationToken cancellationToken)
    {
        var size = SnapshotLimit.Create(limit);
        return size.IsSuccess
            ? await snapshots.Handle(new(after is { } last ? new BranchId(last) : null, size.Value), cancellationToken)
            : size.Error;
    }

    public async ValueTask<Result<OpeningFacts>> GetOpeningAsync(
        Guid branchId,
        string service,
        DateTimeOffset at,
        CancellationToken cancellationToken
    ) =>
        PublishedBranch.ServiceOf(service) is { } known
            ? await openings.Handle(new(new(branchId), known, at), cancellationToken)
            : UnknownService;
}
