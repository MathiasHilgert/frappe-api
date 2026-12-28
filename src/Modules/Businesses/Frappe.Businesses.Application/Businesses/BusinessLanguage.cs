using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>The copy of the language of a business that every request without one reads.</summary>
internal static class BusinessLanguage
{
    /// <summary>Whoever changes it drops the copy, so this only bounds what a lost message may leave.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public static CacheKey KeyOf(TenantId business) => CacheKeys.InTenant(business, "businesses.language");
}
