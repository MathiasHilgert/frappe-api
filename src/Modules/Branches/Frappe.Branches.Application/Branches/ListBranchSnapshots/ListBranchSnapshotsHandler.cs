using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Profiles;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ListBranchSnapshots;

internal sealed class ListBranchSnapshotsHandler(IBranchReader branches, TimeProvider time)
    : IQueryHandler<ListBranchSnapshots, Result<BranchPage>>
{
    public async ValueTask<Result<BranchPage>> Handle(ListBranchSnapshots query, CancellationToken cancellationToken)
    {
        var limit = query.Limit.Value;
        var now = time.GetUtcNow();
        var fetched = await branches.ListInServiceAsync(now, query.After, limit + 1, cancellationToken);
        List<BranchSnapshot> page =
        [
            .. fetched
                .Take(limit)
                .Select(one => new BranchSnapshot(
                    one.Stored.Branch.Id.Value,
                    one.Stored.Branch.Version,
                    PublishedBranch.Of(one.Stored.Branch.Facts),
                    one.Profile.Version,
                    PublishedProfile.Of(one.Profile.Facts),
                    one.Stored.Schedule.Version,
                    PublishedSchedule.Of(one.Stored.Schedule.FactsAt(now))
                )),
        ];
        return new BranchPage(page, fetched.Count > limit ? page[^1].BranchId : null);
    }
}
