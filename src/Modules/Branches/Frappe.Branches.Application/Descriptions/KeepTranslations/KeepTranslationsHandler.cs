using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.KeepTranslations;

/// <summary>
/// The answers of every language arrive at once, so each one holds the row: they wait for their turn, and none has to
/// be sent again.
/// </summary>
internal sealed class KeepTranslationsHandler(IBranchProfileRepository profiles)
    : ICommandHandler<KeepTranslations, Result>
{
    public async ValueTask<Result> Handle(KeepTranslations command, CancellationToken cancellationToken) =>
        await profiles.HoldAsync(command.BranchId, cancellationToken) is { } profile
            ? profile.KeepTranslations(command.Translations)
            : BranchErrors.NotFound(command.BranchId);
}
