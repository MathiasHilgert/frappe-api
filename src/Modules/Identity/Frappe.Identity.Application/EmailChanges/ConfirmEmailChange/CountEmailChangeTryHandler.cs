using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class CountEmailChangeTryHandler(
    IEmailChangeRepository changes,
    ICodeFailures failures,
    IOncePerRun once,
    TimeProvider time
) : ICommandHandler<CountEmailChangeTry, Result<CountedTry>>
{
    public async ValueTask<Result<CountedTry>> Handle(CountEmailChangeTry command, CancellationToken cancellationToken)
    {
        // Somebody else's change is not found, as one that does not exist.
        var change = await changes.GetHeldAsync(command.SubjectId, command.EmailChangeId, cancellationToken);
        if (change is null)
            return EmailChangeErrors.NotFound;

        var attempt = await once.NameTryAsync(cancellationToken);
        var counted = change.CountTry(attempt, time.GetUtcNow());
        if (counted.IsFailure)
            return counted.Error;

        var refused = await once.RunAsync(
            nameof(ICodeFailures),
            async token => await failures.CountAsync(change.NewEmail!, token),
            cancellationToken
        );
        return refused is { } wait
            ? CodeErrors.TooManyFailures(wait)
            : new CountedTry(change.Code.Number, change.NewEmail!);
    }
}
