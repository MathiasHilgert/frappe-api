using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians;

/// <summary>Who a technician is comes from their session, never from the request.</summary>
internal static class Caller
{
    public static TechnicianId Technician(this ICurrentPrincipal principal) => new(Guid.Parse(principal.SubjectId!));
}
