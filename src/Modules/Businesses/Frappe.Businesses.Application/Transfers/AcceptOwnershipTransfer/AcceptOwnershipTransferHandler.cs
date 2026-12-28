using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferred;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.AcceptOwnershipTransfer;

internal sealed class AcceptOwnershipTransferHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<AcceptOwnershipTransfer, Result>
{
    public async ValueTask<Result> Handle(AcceptOwnershipTransfer command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var accepted = business.AcceptTransfer(caller.Person(), time.GetUtcNow());
        if (accepted.IsFailure)
            return accepted.Error;

        businesses.Keep(accepted.Value);
        var (from, to) = (accepted.Value.FromPersonId.Value, accepted.Value.ToPersonId.Value);
        foreach (var person in new[] { from, to })
            sender.Send(new OwnershipTransferredNotification(person, from, to));

        return Result.Success;
    }
}
