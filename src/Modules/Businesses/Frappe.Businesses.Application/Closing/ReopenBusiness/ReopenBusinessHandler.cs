using Frappe.Businesses.Application.Closing.MailBusinessReopened;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.ReopenBusiness;

internal sealed class ReopenBusinessHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<ReopenBusiness, Result>
{
    public async ValueTask<Result> Handle(ReopenBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var person = caller.Person();
        var reopened = business.Reopen(person, time.GetUtcNow());
        if (reopened.IsFailure)
            return reopened.Error;

        sender.SendToOwners(business, owner => new BusinessReopenedNotification(owner, person.Value));
        return Result.Success;
    }
}
