using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians.GetOwnTechnician;

internal sealed class GetOwnTechnicianHandler(IGetOwnTechnicianQueryService technicians, ICurrentPrincipal caller)
    : IQueryHandler<GetOwnTechnician, Result<TechnicianResponse>>
{
    public async ValueTask<Result<TechnicianResponse>> Handle(
        GetOwnTechnician query,
        CancellationToken cancellationToken
    ) =>
        await technicians.GetAsync(caller.Technician(), cancellationToken) is { } technician
            ? technician
            : TechnicianErrors.NotEnrolled;
}
