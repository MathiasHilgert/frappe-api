using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.DeleteTranslation;

internal sealed class DeleteTranslationHandler(
    IBranchRepository branches,
    DescriptionTranslator translator,
    BranchDays days,
    TimeProvider time
) : ICommandHandler<DeleteTranslation, Result>
{
    public async ValueTask<Result> Handle(DeleteTranslation command, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var before = branch.Description;
        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var changed = branch.DeleteTranslation(command.Language, today, now);
        if (changed.IsSuccess)
            await translator.AskAsync(branch, before, cancellationToken);

        return changed;
    }
}
