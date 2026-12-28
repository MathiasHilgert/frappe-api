using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.WithdrawOwnershipTransfer;

internal sealed class WithdrawOwnershipTransferHandler(
    IBusinessRepository businesses,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<WithdrawOwnershipTransfer, Result>
{
    public async ValueTask<Result> Handle(WithdrawOwnershipTransfer command, CancellationToken cancellationToken)
    {
        return await businesses.HoldAsync(caller.Business(), cancellationToken) is { } business
            ? business.WithdrawTransfer(caller.Person(), time.GetUtcNow())
            : BusinessErrors.NotFound;
    }
}
