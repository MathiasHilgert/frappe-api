using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.SendEmailChangeCode;

internal sealed class SendEmailChangeCodeHandler(
    IEmailChangeRepository changes,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<SendEmailChangeCode, Result<EmailChangeResponse>>
{
    public async ValueTask<Result<EmailChangeResponse>> Handle(
        SendEmailChangeCode command,
        CancellationToken cancellationToken
    )
    {
        var change = await changes.GetHeldAsync(caller.Subject(), command.EmailChangeId, cancellationToken);
        if (change is not { ConfirmedAt: null })
            return EmailChangeErrors.NotFound;

        // The commit may land and its answer be lost: the code was sent then, a moment ago, and it was this request.
        var before = await once.RunAsync(
            nameof(EmailCode.SentAt),
            _ => ValueTask.FromResult(change.Code.SentAt),
            cancellationToken
        );
        if (change.Code.SentAt != before)
        {
            afterCommit.MeasureAsked(CodePurpose.EmailChange);
            return EmailChangeResponse.Of(change);
        }

        var sent = change.SendCodeAgain(time.GetUtcNow());
        if (sent.IsFailure)
            return sent.Error;

        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(change.NewEmail!, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        afterCommit.MeasureAsked(CodePurpose.EmailChange);
        return EmailChangeResponse.Of(change);
    }
}
