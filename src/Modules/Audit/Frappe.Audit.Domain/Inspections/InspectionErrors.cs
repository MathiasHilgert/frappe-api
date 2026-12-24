using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain.Inspections;

internal static class InspectionErrors
{
    public const string NoTenantCode = "audit.inspection.no_tenant";

    public static readonly Error NoTenant = Error.BusinessRule(NoTenantCode, "An inspection is of one tenant.");
}
