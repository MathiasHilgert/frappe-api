using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.ShowBusiness;

internal sealed class ShowBusinessHandler(
    IShowBusinessQueryService businesses,
    ITenantErasures erasures,
    ICurrentPrincipal caller,
    TimeProvider time,
    IAuditNote audit
) : IQueryHandler<ShowBusiness, Result<BusinessFile>>
{
    public async ValueTask<Result<BusinessFile>> Handle(ShowBusiness query, CancellationToken cancellationToken)
    {
        var id = caller.Business();
        if (await businesses.FindAsync(id, time.GetUtcNow(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        audit.About<Business>(id.Value.ToString("D"));

        return business with
        {
            Erasure = await erasures.FindAsync(new(id.Value), cancellationToken),
        };
    }
}
