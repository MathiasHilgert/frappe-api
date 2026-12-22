using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class CountPasswordResetTryHandler(
    IPasswordResetRepository resets,
    ICodeFailures failures,
    IOncePerRun once,
    TimeProvider time
) : ICommandHandler<CountPasswordResetTry, Result<CountedTry>>
{
    public async ValueTask<Result<CountedTry>> Handle(
        CountPasswordResetTry command,
        CancellationToken cancellationToken
    )
    {
        if (await resets.GetHeldAsync(command.PasswordResetId, cancellationToken) is not { } reset)
            return PasswordResetErrors.NotFound;

        var attempt = await once.NameTryAsync(cancellationToken);
        var counted = reset.CountTry(attempt, time.GetUtcNow());
        if (counted.IsFailure)
            return counted.Error;

        var refused = await once.RunAsync(
            nameof(ICodeFailures),
            async token => await failures.CountAsync(reset.Email!, token),
            cancellationToken
        );
        return refused is { } wait ? CodeErrors.TooManyFailures(wait) : new CountedTry(reset.Code.Number, reset.Email!);
    }
}
