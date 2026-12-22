using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.RequestPasswordReset;

/// <summary>
/// It never looks whether the address has an account: whoever writes the mail does, so neither the answer nor its time
/// tells.
/// </summary>
internal sealed class RequestPasswordResetHandler(
    IPasswordResetRepository resets,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<RequestPasswordReset, Result<PasswordResetResponse>>
{
    public async ValueTask<Result<PasswordResetResponse>> Handle(
        RequestPasswordReset command,
        CancellationToken cancellationToken
    )
    {
        // The commit may land and its answer be lost: the reset is there, and running again must not make another.
        var id = await once.RunAsync(
            nameof(PasswordResetId),
            _ => ValueTask.FromResult(PasswordResetId.New()),
            cancellationToken
        );
        if (await resets.GetAsync(id, cancellationToken) is { } landed)
        {
            afterCommit.MeasureAsked(CodePurpose.PasswordReset);
            return PasswordResetResponse.Of(landed);
        }

        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(command.Email, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        var reset = PasswordReset.Request(id, command.Email, time.GetUtcNow());
        resets.Add(reset);
        afterCommit.MeasureAsked(CodePurpose.PasswordReset);
        return PasswordResetResponse.Of(reset);
    }
}
