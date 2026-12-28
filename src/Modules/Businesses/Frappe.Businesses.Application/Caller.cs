using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Businesses.Application;

/// <summary>Who asks, and in which business, comes from the session and the route, never from the request.</summary>
internal static class Caller
{
    public static PersonId Person(this ICurrentPrincipal principal) => new(Guid.Parse(principal.SubjectId!));

    /// <summary>The business of the work: the tenant is the business.</summary>
    public static BusinessId Business(this ICurrentPrincipal principal) => new(principal.TenantId!.Value.Value);
}
