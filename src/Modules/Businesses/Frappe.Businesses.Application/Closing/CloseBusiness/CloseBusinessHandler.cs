using Frappe.Businesses.Application.Closing.MailBusinessClosed;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.CloseBusiness;

/// <summary>A closure is counted once, however many times the platform runs the work again.</summary>
internal sealed class CloseBusinessHandler(
    IBusinessRepository businesses,
    IClosureAllowance allowance,
    IOncePerRun once,
    IMessageSender sender,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<CloseBusiness, Result<ClosureResponse>>
{
    public async ValueTask<Result<ClosureResponse>> Handle(CloseBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var closed = business.Close(caller.Person(), time.GetUtcNow());
        if (closed.IsFailure)
            return closed.Error;

        var wait = await once.RunAsync(
            nameof(IClosureAllowance),
            async token => await allowance.TakeAsync(business.Id, token),
            cancellationToken
        );
        if (wait is { } left)
            return BusinessErrors.TooSoon(left);

        sender.SendToOwners(business, person => new BusinessClosedNotification(person));
        return new ClosureResponse(closed.Value);
    }
}
