using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.OfferOwnershipTransfer;

/// <summary>What is offered is counted once, however many times the platform runs the work again.</summary>
internal sealed class OfferOwnershipTransferHandler(
    IBusinessRepository businesses,
    IOfferAllowance allowance,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<OfferOwnershipTransfer, Result<OwnershipTransferResponse>>
{
    public async ValueTask<Result<OwnershipTransferResponse>> Handle(
        OfferOwnershipTransfer command,
        CancellationToken cancellationToken
    )
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var offered = business.OfferTransfer(command.PersonId, caller.Person(), time.GetUtcNow());
        if (offered.IsFailure)
            return offered.Error;

        var wait = await once.RunAsync(
            nameof(IOfferAllowance),
            async token => await allowance.TakeAsync(caller.Person(), command.PersonId, token),
            cancellationToken
        );
        return wait is { } left
            ? OwnershipTransferErrors.TooSoon(left)
            : new OwnershipTransferResponse(offered.Value.PersonId.Value, offered.Value.ExpiresAt);
    }
}
