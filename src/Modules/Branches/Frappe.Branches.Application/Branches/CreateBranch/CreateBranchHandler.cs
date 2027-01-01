using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Rosters;
using Frappe.Branches.Domain.Schedules;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>
/// What is asked to others comes first, and the roster is held after it: two people who create at the same time take
/// turns for as short as it can be, and never pass the maximum.
/// </summary>
internal sealed class CreateBranchHandler(
    IRosterRepository rosters,
    IBranchRepository branches,
    IBranchProfileRepository profiles,
    IScheduleRepository schedules,
    IBusinessesFacade businesses,
    IBranchOptions options,
    BranchPlaces places,
    BranchPresenter presenter,
    ICurrentPrincipal caller,
    BranchDays days,
    TimeProvider time
) : ICommandHandler<CreateBranch, Result<BranchResponse>>
{
    public async ValueTask<Result<BranchResponse>> Handle(CreateBranch command, CancellationToken cancellationToken)
    {
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var type = await FindTypeAsync(command.Type, cancellationToken);
        var isUnknown = command.Type is not null && type is null or { IsRetired: true };
        var place = await places.ChooseAsync(command.Locality, cancellationToken);
        if (
            BranchErrors.Together(
                ("type", isUnknown ? BranchTypeCode.Unknown : null),
                ("locality", place.IsFailure ? place.Error : null)
            ) is
            { } wrong
        )
            return wrong;

        var limit = await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        var now = time.GetUtcNow();
        if (await RefusalOfOneMoreAsync(limit, now, cancellationToken) is { } full)
            return full;

        var copied = await HoldCopiedAsync(command.CopyFrom, cancellationToken);
        if (copied.IsFailure)
            return copied.Error;

        var (other, itsProfile, itsSchedule) = copied.Value;
        type ??= await FindTypeAsync(other!.Type, cancellationToken);
        var branch = Branch.Create(
            BranchId.New(),
            new(
                command.Name,
                type!.Id,
                other?.Offers ?? type.Proposes,
                type.ShowsAddress && other?.IsAddressPublic is not false,
                place.Value.Country,
                new(place.Value.Locality.Code),
                place.Value.Currency
            ),
            now
        );
        var profile = BranchProfile.Of(branch.Id, Locale.Create(business.Value.Language).Value, itsProfile?.Tags ?? []);
        var schedule = itsSchedule is null
            ? Schedule.Of(branch.Id, place.Value.Zone, now)
            : Schedule.Like(itsSchedule, branch.Id, place.Value.Zone, now);
        branches.Add(branch);
        profiles.Add(profile);
        schedules.Add(schedule);
        return presenter.Present(
            new(new(branch, schedule, type.HasStops), profile),
            business.Value,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [place.Value.Locality.Code] = place.Value.Locality.Name,
            },
            pending: [],
            (BranchPresenter.FirstVersion, BranchPresenter.FirstVersion, BranchPresenter.FirstVersion)
        );
    }

    /// <summary>The ones whose last day ended leave their place, though nobody wrote it down until now.</summary>
    private async ValueTask<Error?> RefusalOfOneMoreAsync(
        int limit,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var ended = await days.SettleEveryEndedAsync(now, cancellationToken);
        if (ended.IsFailure)
            return ended.Error;

        return await rosters.CountAsync(cancellationToken) - ended.Value >= limit
            ? BranchErrors.LimitReached(limit)
            : null;
    }

    /// <summary>
    /// The one it is copied from, with its profile and its schedule, all of one moment: somebody may be changing it, or deleting it.
    /// It keeps its type, also when nobody chooses it any more.
    /// </summary>
    private async ValueTask<Result<(Branch? Branch, BranchProfile? Profile, Schedule? Schedule)>> HoldCopiedAsync(
        BranchId? id,
        CancellationToken cancellationToken
    )
    {
        if (id is not { } copied)
            return (null, null, null);

        if (await branches.HoldAsync(copied, cancellationToken) is not { } branch)
            return BranchErrors.Together(("copyFrom", BranchErrors.CopiedNotFound))!;

        var profile = await profiles.HoldAsync(copied, cancellationToken);
        return (branch, profile, await schedules.HoldAsync(copied, cancellationToken));
    }

    private async ValueTask<BranchType?> FindTypeAsync(BranchTypeCode? code, CancellationToken cancellationToken) =>
        code is { } one ? await options.FindTypeAsync(one, cancellationToken) : null;
}
