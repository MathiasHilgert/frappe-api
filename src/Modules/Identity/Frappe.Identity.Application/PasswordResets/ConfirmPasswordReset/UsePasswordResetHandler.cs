using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class UsePasswordResetHandler(IPasswordResetRepository resets, TimeProvider time)
    : ICommandHandler<UsePasswordReset, Result>
{
    public async ValueTask<Result> Handle(UsePasswordReset command, CancellationToken cancellationToken)
    {
        // After the person, as everybody who holds both: another code of it, or a mail asked for again, waits its turn.
        if (await resets.GetHeldAsync(command.PasswordResetId, cancellationToken) is not { } reset)
            return PasswordResetErrors.NotFound;

        var now = time.GetUtcNow();
        var used = reset.Use(now);
        if (used.IsFailure)
            return used.Error;

        await resets.CloseOthersAsync(command.Address, reset.Id, now, cancellationToken);
        return Result.Success;
    }
}
