using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.SettleBusiness;

internal sealed class SettleBusinessHandler(IBusinessRepository businesses, ICurrentPrincipal caller, TimeProvider time)
    : ICommandHandler<SettleBusiness, Result>
{
    public async ValueTask<Result> Handle(SettleBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        business.Settle(time.GetUtcNow());
        return Result.Success;
    }
}
