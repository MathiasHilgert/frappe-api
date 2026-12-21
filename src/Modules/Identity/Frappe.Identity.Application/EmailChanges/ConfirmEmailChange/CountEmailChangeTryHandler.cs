using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class CountEmailChangeTryHandler(IEmailChangeRepository changes, TimeProvider time)
    : ICommandHandler<CountEmailChangeTry, Result<int>>
{
    public async ValueTask<Result<int>> Handle(CountEmailChangeTry command, CancellationToken cancellationToken)
    {
        // Somebody else's change is not found, as one that does not exist.
        var change = await changes.GetAsync(command.SubjectId, command.EmailChangeId, cancellationToken);
        if (change is null)
            return EmailChangeErrors.NotFound;

        var counted = change.CountTry(time.GetUtcNow());
        return counted.IsFailure ? counted.Error : change.Code.Number;
    }
}
