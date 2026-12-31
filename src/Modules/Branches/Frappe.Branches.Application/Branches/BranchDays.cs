using Frappe.Branches.Application.Branches.MailBranchEnded;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches;

/// <summary>Which day of work it is in a branch, which its schedule says.</summary>
internal sealed class BranchDays(
    IBranchReader branches,
    IBranchRepository repository,
    BranchMails mails,
    IWriteFirst first
)
{
    // One transaction, so a bounded batch: what is left waits for the next time.
    private const int BatchSize = 50;

    /// <summary>The days of work of one that is there: whoever asks holds its row, or has just read it.</summary>
    public async ValueTask<Timetable> OfAsync(BranchId id, CancellationToken cancellationToken)
    {
        var stored = (await branches.FindAsync(id, cancellationToken))!;
        return stored.Schedule.AsTimetable(stored.HasStops);
    }

    /// <summary>
    /// The day to judge whether its last one passed. One that has none never closes by itself, so any day will do and
    /// nobody is asked.
    /// </summary>
    public async ValueTask<DateOnly> TodayOfAsync(
        Branch branch,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(branch);
        return branch.LastDay is null
            ? DateOnly.FromDateTime(now.UtcDateTime)
            : (await OfAsync(branch.Id, cancellationToken)).DayOf(now);
    }

    /// <summary>
    /// Writes down that the last day of a branch ended, when nobody did yet: others hear of it before anything else
    /// that happens to it, and so do its owners.
    /// </summary>
    public async ValueTask<Result> SettleAsync(Branch branch, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branch);
        if (branch.LastDay is not { } last || branch.ClosedForGoodAt is not null)
            return Result.Success;

        return Settle(branch, last, await OfAsync(branch.Id, cancellationToken), now)
            ? await TellAsync([branch], cancellationToken)
            : Result.Success;
    }

    /// <summary>
    /// The same of every one whose last day ended, but the ones that somebody holds, which wait for the next time. It says
    /// how many there were. It is for whoever expects no version of a branch.
    /// </summary>
    public ValueTask<Result<int>> SettleEndedAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        SettleEndedAsync(but: null, waits: false, now, cancellationToken);

    /// <summary>
    /// The same for one that is about to be created. It waits for whoever holds one of them: they may be writing down the
    /// very one whose name it takes.
    /// </summary>
    public ValueTask<Result<int>> SettleEveryEndedAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        SettleEndedAsync(but: null, waits: true, now, cancellationToken);

    /// <summary>
    /// The same of the others, for one that is about to take a name or a place: it is written before what that one
    /// changes, so what they had is free by then, and the version that its caller sent is not of them.
    /// </summary>
    public async ValueTask<Result> SettleOthersAsync(
        BranchId one,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var settled = await first.RunAsync(token => SettleEndedAsync(one, waits: true, now, token), cancellationToken);
        return settled.IsFailure ? settled.Error : Result.Success;
    }

    private static bool Settle(Branch branch, DateOnly last, Timetable timetable, DateTimeOffset now) =>
        branch.Settle(timetable.DayOf(now), timetable.BoundsOf(last).End);

    private async ValueTask<Result<int>> SettleEndedAsync(
        BranchId? but,
        bool waits,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        // Nowhere is it a later day than one after the one of UTC, and that one has not ended there.
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var ending = await repository.HoldEndingAsync(today, but, BatchSize, waits, cancellationToken);
        if (ending.Count == 0)
            return 0;

        var stored = (
            await branches.FindAsync([.. ending.Select(branch => branch.Id)], cancellationToken)
        ).ToDictionary(one => one.Branch.Id);
        List<Branch> ended = [];
        foreach (var branch in ending)
        {
            var (_, schedule, hasStops) = stored[branch.Id];
            if (Settle(branch, branch.LastDay!.Value, schedule.AsTimetable(hasStops), now))
                ended.Add(branch);
        }

        if (ended.Count == 0)
            return 0;

        var told = await TellAsync(ended, cancellationToken);
        return told.IsFailure ? told.Error : ended.Count;
    }

    /// <summary>Whoever chose that day was told of then, and may have forgotten: nobody finds out by looking.</summary>
    private ValueTask<Result> TellAsync(IReadOnlyList<Branch> ended, CancellationToken cancellationToken) =>
        mails.SendToOwnersAsync(
            owner =>
                ended.Select(branch => new BranchEndedNotification(
                    branch.Id.Value,
                    owner,
                    branch.LastDay!.Value,
                    branch.ClosedForGoodAt!.Value
                )),
            cancellationToken
        );
}
