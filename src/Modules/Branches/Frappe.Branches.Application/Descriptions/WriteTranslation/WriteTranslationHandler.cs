using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.WriteTranslation;

internal sealed class WriteTranslationHandler(
    IBranchRepository branches,
    DescriptionTranslator translator,
    BranchDays days,
    IKnownLanguages languages,
    TimeProvider time
) : ICommandHandler<WriteTranslation, Result>
{
    public async ValueTask<Result> Handle(WriteTranslation command, CancellationToken cancellationToken)
    {
        if (!languages.IsRead(command.Language))
            return BranchErrors.UnreadLanguage;

        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var before = branch.Description;
        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var changed = branch.WriteTranslation(command.Language, command.Translation, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(branch, before, cancellationToken);

        return changed;
    }
}
