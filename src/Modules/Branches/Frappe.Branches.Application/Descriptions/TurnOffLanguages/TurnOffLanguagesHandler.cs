using Frappe.Branches.Application.Profiles;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.TurnOffLanguages;

internal sealed class TurnOffLanguagesHandler(
    HeldProfiles profiles,
    DescriptionTranslator translator,
    IKnownLanguages languages
) : ICommandHandler<TurnOffLanguages, Result>
{
    public async ValueTask<Result> Handle(TurnOffLanguages command, CancellationToken cancellationToken)
    {
        if (BranchErrors.UnreadLanguages(command.TurnedOff, languages.IsRead) is { } unread)
            return unread;

        var held = await profiles.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (profile, branch, today, now) = held.Value;
        var before = profile.Description;
        var changed = profile.TurnOff(command.TurnedOff, branch.Life, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(profile, branch.Type, before, cancellationToken);

        return changed;
    }
}
