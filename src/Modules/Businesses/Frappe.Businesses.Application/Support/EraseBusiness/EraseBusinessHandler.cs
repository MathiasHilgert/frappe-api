using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.EraseBusiness;

/// <summary>
/// What says who owned it goes here and now. The rest goes in minutes, module by module, and <c>show-business</c> says who
/// is missing.
/// </summary>
internal sealed class EraseBusinessHandler(
    IBusinessRepository businesses,
    ITenantErasures erasures,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<EraseBusiness, Result>
{
    public async ValueTask<Result> Handle(EraseBusiness command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var erased = business.Erase(time.GetUtcNow());
        if (erased.IsFailure)
            return await once.SayAsync(erased, cancellationToken);

        await businesses.ForgetAsync(business.Id, cancellationToken);
        await erasures.AskAsync(new(business.Id.Value), cancellationToken);
        return await once.SayAsync(erased, cancellationToken);
    }
}
