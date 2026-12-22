using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

internal sealed class NameBackupHandler(ITechnicianRepository technicians, ICurrentPrincipal caller)
    : ICommandHandler<NameBackup, Result>
{
    public async ValueTask<Result> Handle(NameBackup command, CancellationToken cancellationToken)
    {
        if (await technicians.GetAsync(caller.Technician(), cancellationToken) is not { } technician)
            return TechnicianErrors.NotEnrolled;

        technician.NameBackup(command.Email);
        return Result.Success;
    }
}
