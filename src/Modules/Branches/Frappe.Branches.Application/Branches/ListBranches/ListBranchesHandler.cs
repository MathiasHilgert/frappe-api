using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ListBranches;

internal sealed class ListBranchesHandler(
    IBranchReader branches,
    IBusinessesFacade businesses,
    BranchPlaces places,
    TimeProvider time
) : IQueryHandler<ListBranches, Result<CursorPage<BranchSummary>>>
{
    private static Error CursorIsGone =>
        Error.Validation([
            new FieldError("cursor", PagingErrors.InvalidCursorCode, "cursor is not one this API returned."),
        ]);

    public async ValueTask<Result<CursorPage<BranchSummary>>> Handle(
        ListBranches query,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        var fetched = await branches.ListAsync(
            query.AreClosedForGood,
            now,
            query.Page.After is { } after ? new(after) : null,
            query.Page.Fetch,
            cancellationToken
        );

        // A page that says there is another is followed by one with something in it, unless its last branch went away
        // in between: whoever reads starts again, and does not take what they have for all there is.
        if (fetched.Count == 0)
            return query.Page.After is null
                ? CursorPage.From<BranchSummary>([], query.Page, one => one.Id)
                : CursorIsGone;

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var names = await places.NameAsync(fetched.Select(whole => whole.Stored.Branch.Locality), cancellationToken);
        if (names.IsFailure)
            return names.Error;

        return CursorPage.From([.. fetched.Select(Summary)], query.Page, one => one.Id);

        BranchSummary Summary(WholeBranch whole)
        {
            var stored = whole.Stored;
            var (id, name, type, locality) = (
                stored.Branch.Id.Value,
                stored.Branch.Name.Value,
                stored.Branch.Type.Value,
                stored.Branch.Locality.Value
            );
            var opening = ShownOpening.At(stored, business.Value.IsActive, now, pending: []);
            return new(
                id,
                name,
                type,
                new(locality, names.Value[locality]),
                stored.Branch.Life.StateOn(opening.BusinessDay),
                BranchPresenter.MissingOf(whole, business.Value, now),
                opening.Branch
            );
        }
    }
}
