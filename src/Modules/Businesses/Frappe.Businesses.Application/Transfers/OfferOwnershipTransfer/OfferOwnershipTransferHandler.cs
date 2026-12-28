using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.OfferOwnershipTransfer;

internal sealed class OfferOwnershipTransferHandler(
    IBusinessRepository businesses,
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
        return offered.IsSuccess
            ? new OwnershipTransferResponse(offered.Value.PersonId.Value, offered.Value.ExpiresAt)
            : offered.Error;
    }
}
