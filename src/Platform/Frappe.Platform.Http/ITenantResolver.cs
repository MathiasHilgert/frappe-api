using Microsoft.AspNetCore.Http;

namespace Frappe.Platform.Http;

/// <summary>Reads the tenant a request names. Applied once by each module's tenant route group, never per
/// endpoint; a global route names no tenant and never asks.</summary>
public interface ITenantResolver
{
    /// <summary>The id of the tenant the request names, or <see langword="null"/> when it names none.</summary>
    Guid? Resolve(HttpContext context);
}
