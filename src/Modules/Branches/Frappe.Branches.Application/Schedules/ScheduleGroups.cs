using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>
/// Does the same in several branches, and tells what happened in each: one that cannot never stops the others.
/// </summary>
internal sealed class ScheduleGroups(HeldSchedules schedules, ICurrentLocale current, TimeProvider time)
{
    public async ValueTask<GroupResponse> EachAsync(
        IReadOnlyList<BranchId> branches,
        Func<HeldSchedule, DateTimeOffset, Result> load,
        CancellationToken cancellationToken
    )
    {
        var held = await schedules.HoldAsync(branches, cancellationToken);
        return Each(branches, held, load);
    }

    /// <summary>The same, for whoever holds them already and had something to ask of them.</summary>
    public GroupResponse Each(
        IReadOnlyList<BranchId> branches,
        IReadOnlyDictionary<BranchId, Result<HeldSchedule>> held,
        Func<HeldSchedule, DateTimeOffset, Result> load
    )
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(load);

        // Now is when they are all held: whoever was changing one of them is done.
        var now = time.GetUtcNow();
        return new([.. branches.Select(id => ResultOf(id, held[id], one => load(one, now)))]);
    }

    private GroupResult ResultOf(BranchId id, Result<HeldSchedule> held, Func<HeldSchedule, Result> load)
    {
        var result = held.IsFailure ? held.Error : load(held.Value);
        if (result.IsSuccess)
            return new(id.Value, GroupOutcome.Loaded, Code: null, Title: null, Detail: null);

        return result.Error.Code switch
        {
            BranchErrors.NotFoundCode => new(id.Value, GroupOutcome.NotFound, Code: null, Title: null, Detail: null),
            TimetableErrors.AlreadyLoadedCode or TimetableErrors.PeriodOverlapsCode => new(
                id.Value,
                GroupOutcome.AlreadyHasOne,
                Code: null,
                Title: null,
                Detail: null
            ),
            var code => new(id.Value, GroupOutcome.Refused, code, TitleOf(code), result.Error.Message),
        };
    }

    /// <summary>The one that the same error has when it is answered alone.</summary>
    private string TitleOf(string code) => Texts.Of(BranchesErrorTexts.ResourceManager, current.Locale).Get(code);
}
