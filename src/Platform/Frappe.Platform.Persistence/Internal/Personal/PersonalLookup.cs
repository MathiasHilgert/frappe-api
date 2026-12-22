using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Persistence.Internal.Personal;

internal sealed class PersonalLookup(PersonalDataProtector protector, ICurrentPrincipal principal) : IPersonalLookup
{
    public byte[] Hash(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var tenant = principal.TenantId
            ?? throw new InvalidOperationException("A personal lookup needs the tenant of a unit of work.");
        return protector.Hash(tenant.Value, value);
    }

    public byte[] HashInNoTenant(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return protector.Hash(PersonalDataProtector.NoTenant, value);
    }
}
