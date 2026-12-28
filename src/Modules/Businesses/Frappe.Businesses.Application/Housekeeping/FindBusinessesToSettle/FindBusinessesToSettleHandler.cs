using Frappe.Businesses.Application.Housekeeping.SettleBusiness;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.FindBusinessesToSettle;

internal sealed class FindBusinessesToSettleHandler(IDueBusinesses due, IMessageSender sender)
    : ICommandHandler<FindBusinessesToSettle, Result>
{
    public async ValueTask<Result> Handle(FindBusinessesToSettle command, CancellationToken cancellationToken)
    {
        // What is left waits for the next tick. Telling one twice changes nothing.
        foreach (var business in await due.ListAsync(command.AsOf, cancellationToken))
            sender.SendTo(new(business.Value), new BusinessIsDue(command.AsOf));

        return Result.Success;
    }
}
