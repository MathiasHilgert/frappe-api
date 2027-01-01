using Frappe.Branches.Application.Attention;
using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Branches;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Attention;

internal sealed class AttentionRepository(BranchesDbContext context) : IAttentionRepository
{
    public async Task<IReadOnlyList<WatchedBranch>> ListWatchedAsync(
        bool isReachedByItsBusiness,
        DateTimeOffset begunBefore,
        CancellationToken cancellationToken
    )
    {
        var ids = await context
            .Database.SqlQuery<Guid>(
                $"""
                SELECT branch.id AS "Value"
                FROM branches.branches AS branch
                JOIN branches.branch_types AS type ON type.id = branch.type
                JOIN branches.branch_profiles AS profile ON profile.id = branch.id
                LEFT JOIN branches.branch_attention AS told ON told.id = branch.id
                WHERE branch.closed_for_good_at IS NULL
                  AND CASE WHEN branch.launched_at IS NULL
                      THEN branch.first_launched_at IS NULL AND branch.created_at <= {begunBefore}
                           AND told.long_in_preparation_at IS NULL
                      ELSE type.has_stops
                           OR (NOT {isReachedByItsBusiness}
                               AND profile.phone IS NULL AND profile.whatsapp IS NULL AND profile.email IS NULL)
                           OR num_nonnulls(told.no_contact_at, told.no_stops_ahead_at, told.closed_without_end_at) > 0
                           OR EXISTS (
                               SELECT FROM branches.periods AS period
                               WHERE period.schedule_id = branch.id AND period.final_day IS NULL)
                      END
                """
            )
            .ToListAsync(cancellationToken);
        if (ids.Count == 0)
            return [];

        List<BranchId> watched = [.. ids.Select(id => new BranchId(id))];
        return await (
            from branch in context.Branches.AsNoTracking()
            join schedule in context.Schedules.AsNoTracking() on branch.Id equals schedule.Id
            join profile in context.Profiles.AsNoTracking() on branch.Id equals profile.Id
            join type in context.Types.AsNoTracking() on branch.Type equals type.Id
            where watched.Contains(branch.Id)
            orderby branch.Id
            select new WatchedBranch(
                new WholeBranch(new StoredBranch(branch, schedule, type.HasStops), profile),
                EF.Property<DateTimeOffset>(branch, "CreatedAt")
            )
        )
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BranchAttention>> HoldAsync(
        IReadOnlyCollection<BranchId> branches,
        CancellationToken cancellationToken
    )
    {
        Guid[] ids = [.. branches.Select(branch => branch.Value)];
        return await context
            .Attention.FromSql($"SELECT * FROM branches.branch_attention WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
    }

    public void Add(BranchAttention attention) => context.Attention.Add(attention);
}
