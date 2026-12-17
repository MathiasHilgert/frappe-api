using Microsoft.AspNetCore.Routing;

namespace Frappe.Platform.Http;

/// <summary>
/// One HTTP endpoint of a module. It holds no logic: it receives the request, converts it, calls one handler and
/// converts the result. The platform discovers it, maps it under the module's route group and runs it as a trigger.
/// </summary>
public interface IEndpoint
{
    /// <summary>
    /// The version of the API the endpoint belongs to: the <c>/v1</c> of its URL. A breaking change is a new
    /// endpoint in a new version; additive changes stay where they are.
    /// </summary>
    int Version => 1;

    /// <summary>
    /// Maps the endpoint. The route is relative to the tenant, or to the version for an <see cref="IGlobalEndpoint"/>.
    /// </summary>
    void Map(IEndpointRouteBuilder app);
}
