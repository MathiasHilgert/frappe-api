using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.EditBranch;

internal sealed class EditBranchHandler(
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBranchOptions options,
    IBusinessesFacade businesses,
    BranchPlaces places,
    BranchDays days,
    DescriptionTranslator translator,
    IKnownLanguages languages,
    TimeProvider time
) : ICommandHandler<EditBranch, Result>
{
    public async ValueTask<Result> Handle(EditBranch command, CancellationToken cancellationToken)
    {
        // What it offers has to open on some day: its schedule is looked at too, held after it as always.
        var isServing = command.Changes.Offers is not null;
        var read = isServing
            ? branches.HoldAsync(command.BranchId, cancellationToken)
            : branches.GetAsync(command.BranchId, cancellationToken);
        if (await read is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var refused = await RefusalOfAsync(branch, command.Changes, cancellationToken);
        if (refused is not null)
            return refused;

        // The name may be the one of a branch whose last day ended, which nobody wrote down until now.
        var now = time.GetUtcNow();
        if (
            command.Changes.Name is { } name
            && !string.Equals(name.Folded, branch.FoldedName, StringComparison.Ordinal)
        )
        {
            var others = await days.SettleOthersAsync(branch.Id, now, cancellationToken);
            if (others.IsFailure)
                return others;
        }

        var before = branch.Description;
        var isWatched = branch.Life.State is BranchState.InService && command.Changes.Contact.TouchHowItIsReached;
        var business = isWatched ? await businesses.GetAsync(cancellationToken) : null;
        var wasReached = IsReached();
        var edited = branch.Edit(command.Changes, await days.TodayOfAsync(branch, now, cancellationToken), now);
        if (edited.IsFailure)
            return edited;

        // One that its business left without a contact goes on: only what this edit takes away is refused.
        if (wasReached && !IsReached())
            return BranchErrors.RequiredInService;

        if (isServing && branch.Life.State is BranchState.InService)
        {
            var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
            var type = (await options.FindTypeAsync(branch.Type, cancellationToken))!;
            if (!type.HasStops && !schedule.OpensFor(branch.Offers, schedule.AsTimetable(hasStops: false).DayOf(now)))
                return BranchErrors.RequiredInService;
        }

        await translator.AskAsync(branch, before, cancellationToken);
        return Result.Success;

        bool IsReached() => business is { IsSuccess: true } && BranchPresenter.IsReached(branch, business.Value);
    }

    private async ValueTask<Error?> RefusalOfAsync(
        Branch branch,
        BranchChanges changes,
        CancellationToken cancellationToken
    )
    {
        var isAccepted = true;
        if (changes.Currency is { } currency && currency != branch.Currency)
        {
            var accepted = await places.AcceptsAsync(branch.Country, currency, cancellationToken);
            if (accepted.IsFailure)
                return accepted.Error;

            isAccepted = accepted.Value;
        }

        // Only what is chosen now has to be on offer: what nobody can choose any more stays with whoever had it.
        var isAnotherType = changes.Type is { } chosen && chosen != branch.Type;
        var type = isAnotherType ? await options.FindTypeAsync(changes.Type!.Value, cancellationToken) : null;
        TagCode[] added = [.. (changes.Tags ?? []).Except(branch.Tags)];
        var offered = added.Length == 0 ? null : await options.OfferedAsync(added, cancellationToken);
        var unknown = BranchErrors.Together(
            ("type", isAnotherType && type is null or { IsRetired: true } ? BranchTypeCode.Unknown : null),
            ("currency", isAccepted ? null : CurrencyCode.NotAccepted),
            ("language", changes.Language is { } spoken && !languages.Has(spoken) ? BranchErrors.UnknownLanguage : null)
        );
        var tags = BranchErrors.UnknownTags(changes.Tags ?? [], tag =>
            branch.Tags.Contains(tag) || offered?.Contains(tag) is true
        );
        if (unknown is not null || tags is not null)
            return Error.Validation([.. unknown?.FieldErrors ?? [], .. tags?.FieldErrors ?? []]);

        if (type is null)
            return null;

        var before = await options.FindTypeAsync(branch.Type, cancellationToken);
        return type.HasStops == before!.HasStops ? null : BranchErrors.NeedsConversion;
    }
}
