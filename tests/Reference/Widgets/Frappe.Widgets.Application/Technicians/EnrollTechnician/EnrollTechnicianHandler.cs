using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians.EnrollTechnician;

internal sealed class EnrollTechnicianHandler(
    ITechnicianRepository technicians,
    ICurrentPrincipal caller,
    ICurrentLocale current
) : ICommandHandler<EnrollTechnician, Result>
{
    public async ValueTask<Result> Handle(EnrollTechnician command, CancellationToken cancellationToken)
    {
        if (await technicians.GetAsync(caller.Technician(), cancellationToken) is not null)
            return TechnicianErrors.AlreadyEnrolled;

        technicians.Add(Technician.Enroll(caller.Technician(), command.Email, current.Locale));
        return Result.Success;
    }
}
