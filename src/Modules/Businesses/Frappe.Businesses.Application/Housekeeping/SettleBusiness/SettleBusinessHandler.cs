using Frappe.Businesses.Application.Closing.MailClosingSoon;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.SettleBusiness;

internal sealed class SettleBusinessHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<SettleBusiness, Result>
{
    public async ValueTask<Result> Handle(SettleBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var now = time.GetUtcNow();
        if (business.RemindOfClosing(now))
            sender.SendToOwners(business, person => new ClosingSoonNotification(person));

        business.Settle(now);
        return Result.Success;
    }
}
