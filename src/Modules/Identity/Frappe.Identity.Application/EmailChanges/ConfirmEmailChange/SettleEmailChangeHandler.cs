using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class SettleEmailChangeHandler(IEmailChangeRepository changes)
    : ICommandHandler<SettleEmailChange, Result>
{
    public async ValueTask<Result> Handle(SettleEmailChange command, CancellationToken cancellationToken)
    {
        // Read once the person is held. It is gone if every session of theirs ended while this one waited.
        if (await changes.GetAsync(command.EmailChangeId, cancellationToken) is not { } change)
            return EmailChangeErrors.NotFound;

        // The other ones they asked for stop counting: the account has the address it was going to have.
        await changes.RemovePendingAsync(change.SubjectId, change.Id, cancellationToken);
        change.Confirm(command.Previous, command.At);
        return Result.Success;
    }
}
