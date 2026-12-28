using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>An <see cref="Actor"/> without the name, which is personal: what may leave the work, inside a message.</summary>
/// <param name="Type">The kind of actor.</param>
/// <param name="Id">Which one, as whoever knows that kind calls it; none when the kind has no ids.</param>
public sealed record ActorReference(string Type, string? Id)
{
    /// <summary>
    /// A whole tenant, and whoever worked in it. Nobody acts as one: it is how the audit calls a tenant that is erased.
    /// </summary>
    public const string TenantType = "tenant";

    public static ActorReference OfTenant(TenantId tenant) => new(TenantType, tenant.Value.ToString("D"));
}
