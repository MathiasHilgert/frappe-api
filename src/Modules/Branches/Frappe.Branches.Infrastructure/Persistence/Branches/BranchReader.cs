using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Rosters;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Branches;

/// <summary>
/// A branch, its schedule, its profile and what its type is are of one statement, so of the same moment: somebody may be deleting
/// it. The lists of the schedule and the tags are one more each, for one branch or for fifty: joined, they would multiply each
/// other. Row-level security scopes all of it to the business of the work.
/// </summary>
internal sealed class BranchReader(BranchesDbContext context) : IBranchReader
{
    /// <summary>
    /// Names are in the order a person expects, whatever the database was created with: <c>Ábaco</c> comes before
    /// <c>bar</c>, and <c>Zorba</c> after both.
    /// </summary>
    private const string ByName = "und-x-icu";

    public Task<StoredBranch?> FindAsync(BranchId id, CancellationToken cancellationToken) =>
        Stored(context.Branches.Where(branch => branch.Id == id))
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<WholeBranch?> FindWholeAsync(BranchId id, CancellationToken cancellationToken) =>
        Whole(context.Branches.Where(branch => branch.Id == id)).AsSplitQuery().SingleOrDefaultAsync(cancellationToken);

    public Task<BranchProfile?> FindProfileAsync(BranchId id, CancellationToken cancellationToken) =>
        context
            .Profiles.AsNoTracking()
            .AsSplitQuery()
            .SingleOrDefaultAsync(profile => profile.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StoredBranch>> FindAsync(
        IReadOnlyCollection<BranchId> ids,
        CancellationToken cancellationToken
    ) =>
        await Stored(context.Branches.Where(branch => ids.Contains(branch.Id)))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StoredBranch>> ListWorkingAsync(CancellationToken cancellationToken) =>
        await Stored(context.Branches.Where(branch => branch.ClosedForGoodAt == null))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WholeBranch>> ListInServiceAsync(
        DateTimeOffset now,
        BranchId? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        var ended = await EndedAsync(now, cancellationToken);
        var page = context.Branches.FromSql(
            $"""
            SELECT * FROM branches.branches
            WHERE launched_at IS NOT NULL
              AND closed_for_good_at IS NULL AND id <> ALL ({ended})
              AND ({after?.Value}::uuid IS NULL OR id > {after?.Value})
            ORDER BY id LIMIT {take}
            """
        );
        return
        [
            .. (await Whole(page).AsSplitQuery().ToListAsync(cancellationToken)).OrderBy(whole =>
                whole.Stored.Branch.Id.Value
            ),
        ];
    }

    public async Task<BranchRoom> RoomAsync(CancellationToken cancellationToken)
    {
        var raisedTo = await context.Rosters.Select(roster => roster.RaisedTo).SingleOrDefaultAsync(cancellationToken);
        var counted = await context.Branches.CountAsync(branch => branch.ClosedForGoodAt == null, cancellationToken);
        return new(raisedTo ?? Roster.Default, counted);
    }

    public Task<TypedBranch?> FindBranchAsync(BranchId id, CancellationToken cancellationToken) =>
        Typed(context.Branches.Where(branch => branch.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<TypedBranch>> FindBranchesAsync(
        IReadOnlyCollection<BranchId> ids,
        CancellationToken cancellationToken
    ) => await Typed(context.Branches.Where(branch => ids.Contains(branch.Id))).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WholeBranch>> ListAsync(
        bool areClosedForGood,
        DateTimeOffset now,
        BranchId? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        var ended = await EndedAsync(now, cancellationToken);
        var page = context.Branches.FromSql(
            $"""
            SELECT * FROM branches.branches
            WHERE (closed_for_good_at IS NOT NULL OR id = ANY ({ended})) = {areClosedForGood}
              AND ({after?.Value}::uuid IS NULL OR (name COLLATE "und-x-icu", id) > (
                  SELECT last.name, last.id FROM branches.branches AS last WHERE last.id = {after?.Value}
              ))
            ORDER BY name COLLATE "und-x-icu", id
            LIMIT {take}
            """
        );
        return await Whole(page).AsSplitQuery().ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The ones whose last day ended and nobody wrote it down yet: none or a few, since a job does it each hour. The
    /// branch itself says whether it ended, and not the query: PostgreSQL reads an hour that the clocks skip or repeat in
    /// another way.
    /// </summary>
    private async Task<Guid[]> EndedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Nowhere is it a later day than one after the one of UTC, and that one has not ended there.
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var ending = await context
            .Branches.Where(branch => branch.LastDay <= today && branch.ClosedForGoodAt == null)
            .Select(branch => branch.Id)
            .ToListAsync(cancellationToken);
        if (ending.Count == 0)
            return [];

        return
        [
            .. from stored in await FindAsync(ending, cancellationToken)
            let day = stored.Schedule.AsTimetable(stored.HasStops).DayOf(now)
            where stored.Branch.Life.StateOn(day) is BranchState.ClosedForGood
            select stored.Branch.Id.Value,
        ];
    }

    private IQueryable<TypedBranch> Typed(IQueryable<Branch> branches) =>
        from branch in branches.AsNoTracking()
        join type in context.Types.AsNoTracking() on branch.Type equals type.Id
        select new TypedBranch(branch, type.HasStops);

    /// <summary>In their order, which a page does not keep once it is joined.</summary>
    private IQueryable<WholeBranch> Whole(IQueryable<Branch> branches) =>
        from branch in branches.AsNoTracking()
        join schedule in context.Schedules.AsNoTracking() on branch.Id equals schedule.Id
        join profile in context.Profiles.AsNoTracking() on branch.Id equals profile.Id
        join type in context.Types.AsNoTracking() on branch.Type equals type.Id
        orderby EF.Functions.Collate((string)(object)branch.Name, ByName), branch.Id
        select new WholeBranch(new StoredBranch(branch, schedule, type.HasStops), profile);

    /// <summary>The same, without what they tell of themselves.</summary>
    private IQueryable<StoredBranch> Stored(IQueryable<Branch> branches) =>
        from branch in branches.AsNoTracking()
        join schedule in context.Schedules.AsNoTracking() on branch.Id equals schedule.Id
        join type in context.Types.AsNoTracking() on branch.Type equals type.Id
        orderby EF.Functions.Collate((string)(object)branch.Name, ByName), branch.Id
        select new StoredBranch(branch, schedule, type.HasStops);
}
