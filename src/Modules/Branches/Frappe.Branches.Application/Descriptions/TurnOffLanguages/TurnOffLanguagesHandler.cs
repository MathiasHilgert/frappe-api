using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.TurnOffLanguages;

internal sealed class TurnOffLanguagesHandler(
    IBranchRepository branches,
    DescriptionTranslator translator,
    BranchDays days,
    IKnownLanguages languages,
    TimeProvider time
) : ICommandHandler<TurnOffLanguages, Result>
{
    public async ValueTask<Result> Handle(TurnOffLanguages command, CancellationToken cancellationToken)
    {
        if (BranchErrors.UnreadLanguages(command.TurnedOff, languages.IsRead) is { } unread)
            return unread;

        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var before = branch.Description;
        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var changed = branch.TurnOff(command.TurnedOff, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(branch, before, cancellationToken);

        return changed;
    }
}
