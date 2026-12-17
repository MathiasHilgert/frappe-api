using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The tenant is in the URL: <c>/v1/businesses/{businessId}/...</c>.</summary>
internal sealed class RouteTenantResolver : ITenantResolver
{
    public Guid? Resolve(HttpContext context) =>
        context.GetRouteValue(TenantRoutes.Parameter) is string value && Guid.TryParse(value, out var tenant)
            ? tenant
            : null;
}
