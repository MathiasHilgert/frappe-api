using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.DeclineOwnershipTransfer;

internal sealed class DeclineOwnershipTransferHandler(
    IBusinessRepository businesses,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<DeclineOwnershipTransfer, Result>
{
    public async ValueTask<Result> Handle(DeclineOwnershipTransfer command, CancellationToken cancellationToken)
    {
        return await businesses.HoldAsync(caller.Business(), cancellationToken) is { } business
            ? business.DeclineTransfer(caller.Person(), time.GetUtcNow())
            : BusinessErrors.NotFound;
    }
}
