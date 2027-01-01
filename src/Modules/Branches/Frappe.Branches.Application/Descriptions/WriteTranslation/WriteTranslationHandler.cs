using Frappe.Branches.Application.Profiles;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.WriteTranslation;

internal sealed class WriteTranslationHandler(
    HeldProfiles profiles,
    DescriptionTranslator translator,
    IKnownLanguages languages
) : ICommandHandler<WriteTranslation, Result>
{
    public async ValueTask<Result> Handle(WriteTranslation command, CancellationToken cancellationToken)
    {
        if (!languages.IsRead(command.Language))
            return BranchErrors.UnreadLanguage;

        var held = await profiles.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (profile, branch, today, now) = held.Value;
        var before = profile.Description;
        var changed = profile.WriteTranslation(command.Language, command.Translation, branch.Life, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(profile, branch.Type, before, cancellationToken);

        return changed;
    }
}
