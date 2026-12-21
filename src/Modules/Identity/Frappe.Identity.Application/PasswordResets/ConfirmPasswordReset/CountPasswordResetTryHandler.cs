using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class CountPasswordResetTryHandler(IPasswordResetRepository resets, TimeProvider time)
    : ICommandHandler<CountPasswordResetTry, Result<int>>
{
    public async ValueTask<Result<int>> Handle(CountPasswordResetTry command, CancellationToken cancellationToken)
    {
        if (await resets.GetAsync(command.PasswordResetId, cancellationToken) is not { } reset)
            return PasswordResetErrors.NotFound;

        var counted = reset.CountTry(time.GetUtcNow());
        return counted.IsFailure ? counted.Error : reset.Code.Number;
    }
}
