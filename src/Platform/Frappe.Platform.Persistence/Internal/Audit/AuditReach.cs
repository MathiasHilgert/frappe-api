using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What a read of the audit reaches.</summary>
/// <param name="IsAuditor">
/// Whether the role reads the entries of everybody, so the statement says whose; the policies say it for any other.
/// </param>
/// <param name="Tenant">Whose, when it is the auditor who asks; <see langword="null"/> for what is of no tenant.</param>
internal sealed record AuditReach(bool IsAuditor, TenantId? Tenant)
{
    /// <summary>What the policies let through, and no address.</summary>
    public static readonly AuditReach OfTheTenant = new(IsAuditor: false, Tenant: null);

    public static AuditReach Of(TenantId? tenant) => new(IsAuditor: true, tenant);
}
