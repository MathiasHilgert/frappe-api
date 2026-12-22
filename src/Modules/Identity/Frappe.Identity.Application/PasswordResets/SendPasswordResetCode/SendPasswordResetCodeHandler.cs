using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.SendPasswordResetCode;

internal sealed class SendPasswordResetCodeHandler(
    IPasswordResetRepository resets,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<SendPasswordResetCode, Result<PasswordResetResponse>>
{
    public async ValueTask<Result<PasswordResetResponse>> Handle(
        SendPasswordResetCode command,
        CancellationToken cancellationToken
    )
    {
        if (await resets.GetHeldAsync(command.PasswordResetId, cancellationToken) is not { } reset)
            return PasswordResetErrors.NotFound;

        // The commit may land and its answer be lost: the code was sent then, a moment ago, and it was this request.
        var before = await once.RunAsync(
            nameof(EmailCode.SentAt),
            _ => ValueTask.FromResult(reset.Code.SentAt),
            cancellationToken
        );
        if (reset.Code.SentAt != before)
        {
            afterCommit.MeasureAsked(CodePurpose.PasswordReset);
            return PasswordResetResponse.Of(reset);
        }

        var sent = reset.SendCodeAgain(time.GetUtcNow());
        if (sent.IsFailure)
            return sent.Error;

        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(reset.Email!, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        afterCommit.MeasureAsked(CodePurpose.PasswordReset);
        return PasswordResetResponse.Of(reset);
    }
}
