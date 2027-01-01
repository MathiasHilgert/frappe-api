using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Attention;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Attention;

/// <summary>Finds out what the branches of the business of the work need, and tells what is new.</summary>
internal sealed class BranchWatch(IAttentionRepository attention, IBusinessesFacade businesses)
{
    public async ValueTask<Result> LookAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        // Nothing is asked of a business that does not work: nor does anything of it.
        if (!business.Value.IsActive)
            return Result.Success;

        var watched = await attention.ListWatchedAsync(
            isReachedByItsBusiness: business.Value.Contact is not { Phone: null, Whatsapp: null, Email: null },
            now.AddDays(-AttentionReasons.LongWhile),
            cancellationToken
        );
        if (watched.Count == 0)
            return Result.Success;

        var told = (
            await attention.HoldAsync([.. watched.Select(one => one.Whole.Stored.Branch.Id)], cancellationToken)
        ).ToDictionary(one => one.Id);
        foreach (var (((branch, schedule, hasStops), profile), createdAt) in watched)
        {
            var needs = AttentionReasons.Of(
                branch.Life,
                branch.FirstLaunchedAt is not null,
                createdAt,
                BranchPresenter.IsReached(profile, business.Value),
                schedule.StopsAhead(now).Count > 0,
                schedule.AsTimetable(hasStops),
                now
            );
            if (!told.TryGetValue(branch.Id, out var before))
            {
                if (needs.Count == 0)
                    continue;

                before = BranchAttention.Of(branch.Id);
                attention.Add(before);
            }

            before.Look(needs, now);
        }

        return Result.Success;
    }
}
