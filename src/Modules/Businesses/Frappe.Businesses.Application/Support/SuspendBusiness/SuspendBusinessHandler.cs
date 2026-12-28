using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Support.MailBusinessSuspended;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.SuspendBusiness;

internal sealed class SuspendBusinessHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<SuspendBusiness, Result>
{
    public async ValueTask<Result> Handle(SuspendBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var suspended = business.Suspend(command.Reason, time.GetUtcNow());
        if (suspended.IsFailure)
            return await once.SayAsync(suspended, cancellationToken);

        sender.SendToOwners(business, person => new BusinessSuspendedNotification(person, command.Reason));
        return await once.SayAsync(suspended, cancellationToken);
    }
}
