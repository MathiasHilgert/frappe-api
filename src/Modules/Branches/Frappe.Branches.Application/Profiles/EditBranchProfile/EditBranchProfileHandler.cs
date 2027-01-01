using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Profiles.EditBranchProfile;

internal sealed class EditBranchProfileHandler(
    HeldProfiles profiles,
    IBranchOptions options,
    IBusinessesFacade businesses,
    DescriptionTranslator translator,
    IKnownLanguages languages
) : ICommandHandler<EditBranchProfile, Result>
{
    public async ValueTask<Result> Handle(EditBranchProfile command, CancellationToken cancellationToken)
    {
        var held = await profiles.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (profile, branch, today, now) = held.Value;
        if (await RefusalOfAsync(profile, command.Changes, cancellationToken) is { } refused)
            return refused;

        var before = profile.Description;
        var isWatched = branch.Life.State is BranchState.InService && command.Changes.Contact.TouchHowItIsReached;
        var business = isWatched ? await businesses.GetAsync(cancellationToken) : null;
        var wasReached = IsReached();
        var edited = profile.Edit(command.Changes, branch.Life, today, now);
        if (edited.IsFailure)
            return edited;

        // One that its business left without a contact goes on: only what this edit takes away is refused.
        if (wasReached && !IsReached())
            return BranchErrors.RequiredInService;

        await translator.AskAsync(profile, branch.Type, before, cancellationToken);
        return Result.Success;

        bool IsReached() => business is { IsSuccess: true } && BranchPresenter.IsReached(profile, business.Value);
    }

    private async ValueTask<Error?> RefusalOfAsync(
        BranchProfile profile,
        BranchProfileChanges changes,
        CancellationToken cancellationToken
    )
    {
        var language = changes.Language is { } spoken && !languages.Has(spoken) ? BranchErrors.UnknownLanguage : null;

        // Only what is chosen now has to be on offer: what nobody can choose any more stays with whoever had it.
        TagCode[] added = [.. (changes.Tags ?? []).Except(profile.Tags)];
        var offered = added.Length == 0 ? null : await options.OfferedAsync(added, cancellationToken);
        var unknown = BranchErrors.Together(("language", language));
        var tags = BranchErrors.UnknownTags(changes.Tags ?? [], tag =>
            profile.Tags.Contains(tag) || offered?.Contains(tag) is true
        );
        return unknown is null && tags is null
            ? null
            : Error.Validation([.. unknown?.FieldErrors ?? [], .. tags?.FieldErrors ?? []]);
    }
}
