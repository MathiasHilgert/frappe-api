using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.RemoveOwner;

internal sealed class RemoveOwnerHandler(IBusinessRepository businesses, ICurrentPrincipal caller, TimeProvider time)
    : ICommandHandler<RemoveOwner, Result>
{
    public async ValueTask<Result> Handle(RemoveOwner command, CancellationToken cancellationToken) =>
        await businesses.HoldAsync(caller.Business(), cancellationToken) is { } business
            ? business.RemoveOwner(command.PersonId, caller.Person(), time.GetUtcNow())
            : BusinessErrors.NotFound;
}
