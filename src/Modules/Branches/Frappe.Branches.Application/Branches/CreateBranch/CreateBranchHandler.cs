using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Schedules;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>
/// What is asked to others comes first, and the place for one more is held after it: two people who create at the same
/// time take turns for as short as it can be.
/// </summary>
internal sealed class CreateBranchHandler(
    IBranchRepository branches,
    IBranchProfileRepository profiles,
    IScheduleRepository schedules,
    IBusinessesFacade businesses,
    IBranchOptions options,
    BranchPlaces places,
    BranchCapacity capacity,
    BranchPresenter presenter
) : ICommandHandler<CreateBranch, Result<BranchResponse>>
{
    public async ValueTask<Result<BranchResponse>> Handle(CreateBranch command, CancellationToken cancellationToken)
    {
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var chosen = await FindChosenAsync(command.Source, cancellationToken);
        var place = await places.ChooseAsync(command.Locality, cancellationToken);
        if (
            BranchErrors.Together(
                ("type", chosen.IsFailure ? chosen.Error : null),
                ("locality", place.IsFailure ? place.Error : null)
            ) is
            { } wrong
        )
            return wrong;

        var judged = await capacity.CheckForCreationAsync(cancellationToken);
        if (judged.IsFailure)
            return judged.Error;

        var started = command.Source is BranchSource.CopyOf copy
            ? await StartLikeAsync(copy.Branch, cancellationToken)
            : BranchStart.As(chosen.Value!);
        if (started.IsFailure)
            return started.Error;

        var (now, start) = (judged.Value, started.Value);
        var branch = Branch.Create(
            BranchId.New(),
            new(
                command.Name,
                start.Type.Id,
                start.Offers,
                start.IsAddressPublic,
                place.Value.Country,
                new(place.Value.Locality.Code),
                place.Value.Currency
            ),
            now
        );
        var profile = BranchProfile.Of(branch.Id, Locale.Create(business.Value.Language).Value, start.Tags);
        var schedule = start.Schedule is { } other
            ? Schedule.Like(other, branch.Id, place.Value.Zone, now)
            : Schedule.Of(branch.Id, place.Value.Zone, now);
        branches.Add(branch);
        profiles.Add(profile);
        schedules.Add(schedule);
        return presenter.Present(
            new(new(branch, schedule, start.Type.HasStops), profile),
            business.Value,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [place.Value.Locality.Code] = place.Value.Locality.Name,
            },
            pending: [],
            (BranchPresenter.FirstVersion, BranchPresenter.FirstVersion, BranchPresenter.FirstVersion)
        );
    }

    /// <summary>The type that was chosen, which has to be on offer. None for a copy, which brings its own.</summary>
    private async ValueTask<Result<BranchType?>> FindChosenAsync(
        BranchSource source,
        CancellationToken cancellationToken
    )
    {
        if (source is not BranchSource.ByType chosen)
            return Result.Of<BranchType?>(null);

        return await options.FindTypeAsync(chosen.Type, cancellationToken) is { IsRetired: false } type
            ? type
            : BranchTypeCode.Unknown;
    }

    /// <summary>
    /// The one it is copied from, with its profile and its schedule, all of one moment: somebody may be changing it, or deleting it.
    /// It keeps its type, also when nobody chooses it any more.
    /// </summary>
    private async ValueTask<Result<BranchStart>> StartLikeAsync(BranchId copied, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(copied, cancellationToken) is not { } other)
            return BranchErrors.Together(("copyFrom", BranchErrors.CopiedNotFound))!;

        var itsProfile = await profiles.HoldAsync(copied, cancellationToken);
        var itsSchedule = await schedules.HoldAsync(copied, cancellationToken);
        var itsType = await options.FindTypeAsync(other.Type, cancellationToken);
        return BranchStart.Like(other, itsType!, itsProfile, itsSchedule);
    }
}
