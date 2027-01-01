using Frappe.Branches.Application.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.DeleteTranslation;

internal sealed class DeleteTranslationHandler(HeldProfiles profiles, DescriptionTranslator translator)
    : ICommandHandler<DeleteTranslation, Result>
{
    public async ValueTask<Result> Handle(DeleteTranslation command, CancellationToken cancellationToken)
    {
        var held = await profiles.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (profile, branch, today, now) = held.Value;
        var before = profile.Description;
        var changed = profile.DeleteTranslation(command.Language, branch.Life, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(profile, branch.Type, before, cancellationToken);

        return changed;
    }
}
