using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.KeepTranslations;

/// <summary>
/// The answers of every language arrive at once, so each one holds the row: they wait for their turn, and none has to be sent
/// again.
/// </summary>
internal sealed class KeepTranslationsHandler(IBranchRepository branches) : ICommandHandler<KeepTranslations, Result>
{
    public async ValueTask<Result> Handle(KeepTranslations command, CancellationToken cancellationToken) =>
        await branches.HoldAsync(command.BranchId, cancellationToken) is { } branch
            ? branch.KeepTranslations(command.Translations)
            : BranchErrors.NotFound(command.BranchId);
}
