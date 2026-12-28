using Frappe.Businesses.Application.Closing.MailBusinessReopened;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.RecoverBusiness;

/// <summary>It never looks at how many businesses its primary owner has: it was theirs already.</summary>
internal sealed class RecoverBusinessHandler(
    IBusinessRepository businesses,
    IMessageSender sender,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<RecoverBusiness, Result>
{
    public async ValueTask<Result> Handle(RecoverBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var recovered = business.Recover(time.GetUtcNow());
        if (recovered.IsFailure)
            return await once.SayAsync(recovered, cancellationToken);

        sender.SendToOwners(business, person => new BusinessReopenedNotification(person, ReopenedBy: null));
        return await once.SayAsync(recovered, cancellationToken);
    }
}
