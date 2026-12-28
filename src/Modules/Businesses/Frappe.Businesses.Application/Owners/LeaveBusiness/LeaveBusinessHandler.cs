using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.LeaveBusiness;

internal sealed class LeaveBusinessHandler(IBusinessRepository businesses, ICurrentPrincipal caller, TimeProvider time)
    : ICommandHandler<LeaveBusiness, Result>
{
    public async ValueTask<Result> Handle(LeaveBusiness command, CancellationToken cancellationToken) =>
        await businesses.HoldAsync(caller.Business(), cancellationToken) is { } business
            ? business.Leave(caller.Person(), time.GetUtcNow())
            : BusinessErrors.NotFound;
}
