using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Support.MailBusinessReinstated;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.ReinstateBusiness;

internal sealed class ReinstateBusinessHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<ReinstateBusiness, Result>
{
    public async ValueTask<Result> Handle(ReinstateBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var reinstated = business.Reinstate(time.GetUtcNow());
        if (reinstated.IsFailure)
            return await once.SayAsync(reinstated, cancellationToken);

        sender.SendToOwners(business, person => new BusinessReinstatedNotification(person));
        return await once.SayAsync(reinstated, cancellationToken);
    }
}
